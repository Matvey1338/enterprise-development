using DryCleaning.Application.Services;
using DryCleaning.Contracts.Interfaces;
using DryCleaning.Domain.Interfaces;
using DryCleaning.Domain.Seeds;
using DryCleaning.Infrastructure.EfCore;
using DryCleaning.Infrastructure.InMemory;

namespace DryCleaning.Api.Extensions;

/// <summary>
/// Регистрация сервисов приложения и репозиториев в контейнере зависимостей
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Регистрирует хранилище предметной области по конфигурации приложения:
    /// если задана строка подключения cleaning-db, используются репозитории
    /// на Entity Framework Core с базой данных MySQL, как при запуске под
    /// оркестратором Aspire; иначе - хранилище в памяти с данными генератора,
    /// как при локальном запуске без базы данных и в интеграционных тестах
    /// </summary>
    /// <param name="services">Коллекция сервисов</param>
    /// <param name="configuration">Конфигурация приложения</param>
    /// <returns>Признак использования базы данных, для которой при старте применяются миграции</returns>
    public static bool AddRepositories(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("cleaning-db");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddInMemoryRepositories();
            return false;
        }

        services.AddEfCoreInfrastructure(connectionString);
        return true;
    }

    /// <summary>
    /// Регистрирует общее хранилище в памяти с данными генератора
    /// </summary>
    public static IServiceCollection AddInMemoryRepositories(this IServiceCollection services)
    {
        var data = DryCleaningDataSeeder.Create();
        services.AddSingleton<ICategoryRepository>(_ => new InMemoryCategoryRepository(data.Categories));
        services.AddSingleton<IClientRepository>(_ => new InMemoryClientRepository(data.Clients));
        services.AddSingleton<IItemRepository>(_ => new InMemoryItemRepository(data.Items));
        services.AddSingleton<IOrderRepository>(_ => new InMemoryOrderRepository(data.Orders));
        return services;
    }

    /// <summary>
    /// Регистрирует отдельные сервисы для категорий, клиентов, изделий и заказов
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<IItemService, ItemService>();
        services.AddScoped<IOrderService, OrderService>();
        return services;
    }
}
