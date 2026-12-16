using System.Text.Json;
using DryCleaning.Contracts.Generation;
using Microsoft.Extensions.Logging;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace DryCleaning.Generator;

/// <summary>
/// Публикация пакетов данных в NATS JetStream. При недоступности брокера
/// выполняются повторные попытки с нарастающим интервалом; идентификатор
/// пакета передаётся заголовком Nats-Msg-Id, поэтому повторная публикация
/// того же пакета отбрасывается сервером как дубликат и считается успешной:
/// сообщение уже сохранено в потоке
/// </summary>
public sealed class NatsBatchPublisher : IAsyncDisposable
{
    private readonly string _url;
    private readonly string _streamName;
    private readonly string _subjectName;
    private readonly ILogger<NatsBatchPublisher> _logger;
    private NatsConnection? _connection;

    public NatsBatchPublisher(
        string url,
        string streamName,
        string subjectName,
        ILogger<NatsBatchPublisher> logger)
    {
        _url = url;
        _streamName = streamName;
        _subjectName = subjectName;
        _logger = logger;
    }

    /// <summary>
    /// Публикует пакет в поток JetStream, при необходимости создавая поток.
    /// Повторяет попытки до тех пор, пока публикация не завершится успешно
    /// или не будет запрошена отмена операции
    /// </summary>
    /// <param name="batch">Пакет данных</param>
    /// <param name="cancellationToken">Токен отмены</param>
    public async Task PublishAsync(GeneratedDataBatch batch, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(batch, GenerationProtocol.JsonOptions);
        if (body.Length > GenerationProtocol.MaxMessageBytes)
        {
            throw new InvalidOperationException(
                $"Сериализованный пакет превышает {GenerationProtocol.MaxMessageBytes} байт.");
        }

        var retrySeconds = 1;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (_connection is null)
                {
                    var connection = new NatsConnection(new NatsOpts
                    {
                        Url = _url,
                        Name = "drycleaning-generator",
                        ConnectTimeout = TimeSpan.FromSeconds(5),
                    });
                    await connection.ConnectAsync();
                    // Поле присваивается сразу после подключения: при ошибке
                    // подготовки потока catch закроет соединение через
                    // DisposeAsync, и повторная попытка не оставит его открытым
                    _connection = connection;
                    await EnsureStreamAsync(connection, cancellationToken);
                    _logger.LogInformation(
                        "Соединение с NATS установлено, поток {StreamName} готов.", _streamName);
                }

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                var jetStream = new NatsJSContext(_connection);
                var ack = await jetStream.PublishAsync(
                    _subjectName,
                    body,
                    headers: new NatsHeaders { ["Nats-Msg-Id"] = batch.MessageId.ToString() },
                    cancellationToken: timeout.Token);
                ack.EnsureSuccess();
                return;
            }
            catch (NatsJSDuplicateMessageException)
            {
                // Брокер уже сохранил сообщение с этим идентификатором: повторная
                // публикация после потерянного подтверждения отбрасывается
                // сервером как дубликат, цель публикации достигнута
                _logger.LogInformation(
                    "Пакет {MessageId} уже сохранён в потоке {StreamName} как дубликат.",
                    batch.MessageId,
                    _streamName);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Публикация пакета {MessageId} в NATS не удалась, повторная попытка через {RetrySeconds} с.",
                    batch.MessageId,
                    retrySeconds);
                await DisposeAsync();
                await Task.Delay(TimeSpan.FromSeconds(retrySeconds), cancellationToken);
                retrySeconds = Math.Min(retrySeconds * 2, 30);
            }
        }
    }

    /// <summary>
    /// Поток создаётся идемпотентно: существует - обновляется по составу
    /// субъектов, не существует - создаётся заново
    /// </summary>
    private async Task EnsureStreamAsync(NatsConnection connection, CancellationToken cancellationToken)
    {
        var jetStream = new NatsJSContext(connection);
        await jetStream.CreateOrUpdateStreamAsync(
            new StreamConfig(_streamName, [_subjectName]),
            cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
