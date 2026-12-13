using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DryCleaning.Generator;

/// <summary>
/// Фоновый генератор пакетов данных: создаёт пакеты с заданным интервалом
/// и публикует их в NATS. После отправки заданного числа пакетов останавливает
/// приложение; при BatchCount равном нулю генерация продолжается бесконечно
/// </summary>
public sealed class GeneratorWorker(
    DryCleaningDataGenerator generator,
    NatsBatchPublisher publisher,
    IOptions<GeneratorOptions> options,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        for (var sent = 0; settings.BatchCount == 0 || sent < settings.BatchCount; sent++)
        {
            var batch = generator.CreateBatch(settings.BatchSize, DateTime.Now);
            await publisher.PublishAsync(batch, stoppingToken);

            if (settings.BatchCount == 0 || sent + 1 < settings.BatchCount)
            {
                await Task.Delay(TimeSpan.FromSeconds(settings.IntervalSeconds), stoppingToken);
            }
        }

        lifetime.StopApplication();
    }
}
