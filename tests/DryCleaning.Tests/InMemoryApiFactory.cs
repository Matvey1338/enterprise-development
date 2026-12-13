using DryCleaning.Api.Controllers;
using DryCleaning.Domain.Interfaces;
using DryCleaning.Domain.Seeds;
using DryCleaning.Infrastructure.InMemory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DryCleaning.Tests;

/// <summary>
/// API для unit-тестов по HTTP: фиктивная строка подключения передаётся
/// через UseSetting — фабрика превращает её в аргумент командной строки,
/// который попадает в builder.Configuration до выполнения Program.cs
/// (в отличие от ConfigureAppConfiguration, срабатывающего после регистраций).
/// Миграции отключены, EF-репозитории явно заменяются на in-memory
/// с данными генератора, получатель NATS выключен флагом Nats:Enabled.
/// Рабочий API всегда использует MySQL и слушает брокер NATS
/// </summary>
public class InMemoryApiFactory : WebApplicationFactory<ClientsController>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:cleaning-db", "Server=localhost;Database=unused;User=unused");
        builder.UseSetting("Database:MigrateAtStartup", "false");
        builder.UseSetting("Nats:Enabled", "false");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Logging:LogLevel:Default"] = "None",
            }));
        builder.ConfigureServices(services =>
        {
            var data = DryCleaningDataSeeder.Create();
            services.RemoveAll<ICategoryRepository>();
            services.RemoveAll<IClientRepository>();
            services.RemoveAll<IItemRepository>();
            services.RemoveAll<IOrderRepository>();
            services.AddSingleton<ICategoryRepository>(new InMemoryCategoryRepository(data.Categories));
            services.AddSingleton<IClientRepository>(new InMemoryClientRepository(data.Clients));
            services.AddSingleton<IItemRepository>(new InMemoryItemRepository(data.Items));
            services.AddSingleton<IOrderRepository>(new InMemoryOrderRepository(data.Orders));
        });
    }
}