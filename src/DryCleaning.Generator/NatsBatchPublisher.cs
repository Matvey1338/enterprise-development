using System.Text.Json;
using DryCleaning.Contracts.Generation;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace DryCleaning.Generator;

/// <summary>
/// Публикация пакетов в JetStream: сервер подтверждает запись сообщения
/// в поток, поэтому отправка надёжна. При недоступности брокера попытки
/// повторяются с нарастающей паузой; тот же пакет продолжает отправляться
/// с тем же MessageId, поэтому повтор после сбоя не создаёт дублей
/// </summary>
public sealed class NatsBatchPublisher : IAsyncDisposable
{
    private readonly NatsOpts _opts;
    private readonly string _subject;
    private readonly ILogger<NatsBatchPublisher> _logger;
    private NatsConnection? _connection;
    private NatsJSContext? _jetStream;

    public NatsBatchPublisher(string connectionString, string subject, ILogger<NatsBatchPublisher> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        _opts = new NatsOpts { Url = connectionString, Name = "drycleaning-generator" };
        _subject = subject;
        _logger = logger;
    }

    /// <summary>
    /// Отправляет пакет и дожидается подтверждения записи в поток;
    /// при сбое повторяет попытку через нарастающую паузу 1..30 с
    /// </summary>
    /// <param name="batch">Пакет данных</param>
    /// <param name="cancellationToken">Токен отмены</param>
    public async Task PublishAsync(GeneratedDataBatch batch, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(batch, GenerationProtocol.JsonOptions);
        if (payload.Length > GenerationProtocol.MaxMessageBytes)
        {
            throw new InvalidOperationException(
                $"Размер пакета превышает {GenerationProtocol.MaxMessageBytes / 1024} КиБ.");
        }

        var retrySeconds = 1;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (_jetStream is null)
                {
                    _connection = new NatsConnection(_opts);
                    _jetStream = new NatsJSContext(_connection);
                    // Поток покрывает основной subject и subject отклонённых
                    // пакетов; создание идемпотентно - существующий поток
                    // с теми же subject возвращается без ошибки
                    await _jetStream.CreateStreamAsync(
                        new StreamConfig(GenerationProtocol.StreamName,
                            [_subject, _subject + GenerationProtocol.RejectedSubjectSuffix]),
                        cancellationToken);
                }

                var ack = await _jetStream.PublishAsync(_subject, payload,
                    cancellationToken: cancellationToken);
                ack.EnsureSuccess();
                _logger.LogInformation(
                    "Пакет {MessageId} записан в NATS: {Categories} категорий, {Clients} клиентов, {Items} изделий, {Orders} заказов",
                    batch.MessageId, batch.Categories.Count, batch.Clients.Count,
                    batch.Items.Count, batch.Orders.Count);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    "Публикация пакета {MessageId} в NATS не удалась ({ErrorType}): {Message}. Повтор через {Seconds} с.",
                    batch.MessageId, exception.GetType().Name, exception.Message, retrySeconds);
                await CloseAsync();
            }

            await Task.Delay(TimeSpan.FromSeconds(retrySeconds), cancellationToken);
            retrySeconds = Math.Min(retrySeconds * 2, 30);
        }
    }

    /// <summary>
    /// Закрывает соединение с брокером: следующая попытка подключится заново
    /// </summary>
    private async Task CloseAsync()
    {
        _jetStream = null;
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await CloseAsync();
    }
}
