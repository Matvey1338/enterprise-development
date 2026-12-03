using DryCleaning.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Регистрация хранилища на основе Entity Framework Core в контейнере зависимостей
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Регистрирует контекст базы данных химчистки для MySQL и репозитории;
    /// контекст и репозитории живут в пределах одного запроса
    /// </summary>
    /// <param name="services">Коллекция сервисов</param>
    /// <param name="connectionString">Строка подключения к MySQL</param>
    public static IServiceCollection AddEfCoreInfrastructure(
        this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<CleaningDbContext>(options =>
            options.UseMySQL(connectionString));

        services.AddScoped<ICategoryRepository, EfCategoryRepository>();
        services.AddScoped<IClientRepository, EfClientRepository>();
        services.AddScoped<IItemRepository, EfItemRepository>();
        services.AddScoped<IOrderRepository, EfOrderRepository>();
        return services;
    }

    /// <summary>
    /// Применяет отложенные миграции базы данных химчистки при старте приложения:
    /// InitialCreate создаёт схему таблиц, SeedInitialData заполняет их начальными
    /// данными; повторные запуски не выполняют уже применённые миграции
    /// </summary>
    /// <param name="provider">Провайдер сервисов приложения</param>
    public static async Task MigrateCleaningDatabaseAsync(this IServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CleaningDbContext>();
        await context.Database.MigrateAsync();
    }
}
