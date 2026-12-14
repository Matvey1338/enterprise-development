using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using DryCleaning.Contracts.Generation;
using DryCleaning.Contracts.Interfaces;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace DryCleaning.Api.Generation;

/// <summary>
/// Получает пакеты сгенерированных данных из потока NATS JetStream по одному.
/// Подтверждение отправляется только после фиксации транзакции импорта.
/// Некорректные пакеты пересылаются в субъект отбракованных и подтверждаются,
/// поэтому не блокируют поток. При ошибках базы данных пакет остаётся
/// неподтверждённым: после повторного подключения JetStream доставит его снова.
/// Внешний цикл переподключается к брокеру с нарастающей паузой
/// </summary>
public sealed class GeneratedDataConsumer(
    IConfiguration configuration,
    IOptions<NatsConsumerOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<GeneratedDataConsumer> logger) : BackgroundService, IHealthCheck
{
    private volatile bool _ready;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var url = configuration.GetConnectionString("nats")
            ?? throw new InvalidOperationException(
                "Не задана строка подключения к NATS (ConnectionStrings:nats). "
                + "Запустите сервер под оркестратором Aspire или задайте переменную окружения "
                + "ConnectionStrings__nats.");
        var retrySeconds = options.Value.RetryDelaySeconds;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(url, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    "Получатель NATS переподключается после {ErrorType}. Повтор через {Seconds} с.",
                    exception.GetType().Name, retrySeconds);
            }
            finally
            {
                _ready = false;
            }

            await Task.Delay(TimeSpan.FromSeconds(retrySeconds), stoppingToken);
            retrySeconds = Math.Min(retrySeconds * 2, 30);
        }
    }

    /// <summary>
    /// Подключается к NATS, создаёт долговременного потребителя потока
    /// и обрабатывает пакеты, пока соединение не прервётся
    /// </summary>
    private async Task ConsumeAsync(string url, CancellationToken stoppingToken)
    {
        var settings = options.Value;
        await using var connection = new NatsConnection(new NatsOpts
        {
            Url = url,
            Name = "drycleaning-api",
            ConnectTimeout = TimeSpan.FromSeconds(5),
        });
        await connection.ConnectAsync();

        // Долговременный потребитель с явным подтверждением хранит позицию
        // чтения потока: пакеты, опубликованные до старта сервера,
        // также будут получены и обработаны
        var jetStream = new NatsJSContext(connection);

        // Поток обеспечивается получателем идемпотентно — как декларация
        // очереди получателем RabbitMQ: сервер стартует раньше генератора
        // и сам создаёт поток, если тот ещё не существует
        await jetStream.CreateOrUpdateStreamAsync(
            new StreamConfig(settings.StreamName, [settings.SubjectName]),
            stoppingToken);

        var consumer = await jetStream.CreateOrUpdateConsumerAsync(
            settings.StreamName,
            new ConsumerConfig(settings.ConsumerName)
            {
                DurableName = settings.ConsumerName,
                FilterSubject = settings.SubjectName,
                AckWait = TimeSpan.FromSeconds(settings.AckWaitSeconds),
            },
            stoppingToken);

        _ready = true;
        logger.LogInformation(
            "Получатель готов: поток {StreamName}, субъект {SubjectName}.",
            settings.StreamName, settings.SubjectName);

        await foreach (var message in consumer.ConsumeAsync<byte[]>(cancellationToken: stoppingToken))
        {
            await ProcessAsync(message, connection, settings, stoppingToken);
        }
    }

    /// <summary>
    /// Обрабатывает один пакет: импортирует его в базу данных и подтверждает.
    /// Некорректный пакет пересылается в субъект отбракованных и подтверждается.
    /// Ошибка базы данных прерывает обработку без подтверждения: сообщение
    /// будет доставлено повторно, а внешний цикл переподключит получателя
    /// </summary>
    private async Task ProcessAsync(
        INatsJSMsg<byte[]> message,
        NatsConnection connection,
        NatsConsumerOptions settings,
        CancellationToken cancellationToken)
    {
        try
        {
            if (message.Data is null || message.Data.Length > GenerationProtocol.MaxMessageBytes)
            {
                throw new ValidationException($"Размер пакета превышает {GenerationProtocol.MaxMessageBytes} байт.");
            }

            // Тело сообщения разбирается до выхода из цикла обработки,
            // пока память принадлежит клиенту NATS
            var batch = JsonSerializer.Deserialize<GeneratedDataBatch>(message.Data, GenerationProtocol.JsonOptions)
                ?? throw new ValidationException("Получен пустой пакет.");
            await using var scope = scopeFactory.CreateAsyncScope();
            var imported = await scope.ServiceProvider.GetRequiredService<IGeneratedDataImporter>()
                .ImportAsync(batch, cancellationToken);
            await message.AckAsync(cancellationToken: cancellationToken);
            logger.LogInformation("Пакет {MessageId}: {Result}.", batch.MessageId,
                imported ? "сохранён" : "уже обработан, повтор пропущен");
        }
        catch (Exception exception) when (exception is JsonException or ValidationException)
        {
            logger.LogWarning(
                "Некорректный пакет отправлен в субъект отбракованных сообщений: {ErrorType}.",
                exception.GetType().Name);

            // Пересылка исходного тела через core NATS: субъект отбракованных
            // не входит в фильтры потока JetStream и не будет обработан повторно
            await connection.PublishAsync(settings.RejectedSubjectName, message.Data, cancellationToken: cancellationToken);
            await message.AckAsync(cancellationToken: cancellationToken);
        }
    }

    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(_ready
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Получатель NATS не подключён."));
}
