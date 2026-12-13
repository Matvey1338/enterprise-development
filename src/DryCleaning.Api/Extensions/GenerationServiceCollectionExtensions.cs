using DryCleaning.Api.Generation;
using DryCleaning.Contracts.Interfaces;
using DryCleaning.Infrastructure.EfCore.Generation;

namespace DryCleaning.Api.Extensions;

/// <summary>
/// Регистрация импорта пакетов сгенерированных данных и их получателя из NATS
/// </summary>
public static class GenerationServiceCollectionExtensions
{
    /// <summary>
    /// Регистрирует импортёр пакетов сгенерированных данных, а при включённом
    /// NATS — фонового получателя пакетов с проверкой готовности в health check.
    /// Флаг Nats:Enabled=false отключает получателя: используется юнит-тестами
    /// API, которые работают без брокера сообщений
    /// </summary>
    /// <param name="services">Коллекция сервисов</param>
    /// <param name="configuration">Конфигурация приложения</param>
    public static IServiceCollection AddGeneratedDataConsumer(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IGeneratedDataImporter, EfGeneratedDataImporter>();
        if (configuration.GetValue("Nats:Enabled", true))
        {
            services.AddOptions<NatsConsumerOptions>()
                .BindConfiguration("Nats")
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<GeneratedDataConsumer>();
            services.AddHostedService(provider => provider.GetRequiredService<GeneratedDataConsumer>());
            services.AddHealthChecks().AddCheck<GeneratedDataConsumer>("nats-consumer");
        }

        return services;
    }
}
