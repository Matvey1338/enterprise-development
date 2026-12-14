using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using DryCleaning.Infrastructure.EfCore;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Tests.Integration;

[CollectionDefinition("Aspire")]
public class AspireCollection : ICollectionFixture<AspireFixture>;

/// <summary>
/// Запускает настоящий AppHost: контейнеры MySQL и NATS, разовые миграции,
/// сервер API и генератор данных — без рабочих Docker-томов и с динамическими
/// портами, поэтому тесты не влияют на локальные данные. Порядок запуска
/// повторяет цепочку оркестратора: база и брокер готовы, миграции завершены,
/// сервер прошёл проверку /health, генератор отправил пакет и завершился
/// </summary>
public sealed class AspireFixture : IAsyncLifetime
{
    private IDistributedApplicationTestingBuilder? _builder;
    private DistributedApplication? _application;

    public string ConnectionString { get; private set; } = string.Empty;
    public string NatsConnectionString { get; private set; } = string.Empty;

    public HttpClient CreateHttpClient() => _application!.CreateHttpClient("api", "http");

    public CleaningDbContext CreateContext() => new(new DbContextOptionsBuilder<CleaningDbContext>()
        .UseMySQL(ConnectionString).Options);

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var token = timeout.Token;
        try
        {
            _builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.DryCleaning_AppHost>(
                ["UseVolumes=false", $"Parameters:mysql-password=test-{Guid.NewGuid():N}"], token);
            var mysql = _builder.Resources.Single(resource => resource.Name == "mysql");
            Assert.Empty(mysql.Annotations.OfType<ContainerMountAnnotation>());
            var nats = _builder.Resources.Single(resource => resource.Name == "nats");
            Assert.Empty(nats.Annotations.OfType<ContainerMountAnnotation>());

            _application = await _builder.BuildAsync(token);
            await _application.StartAsync(token);
            await _application.ResourceNotifications.WaitForResourceHealthyAsync("mysql", token);
            await _application.ResourceNotifications.WaitForResourceHealthyAsync("nats", token);
            await _application.ResourceNotifications.WaitForResourceAsync(
                "migrations", KnownResourceStates.Finished, token);
            await _application.ResourceNotifications.WaitForResourceHealthyAsync("api", token);
            ConnectionString = await _application.GetConnectionStringAsync("cleaning-db", token)
                ?? throw new InvalidOperationException(
                    "Aspire не предоставил строку подключения к тестовой базе.");
            NatsConnectionString = await _application.GetConnectionStringAsync("nats", token)
                ?? throw new InvalidOperationException(
                    "Aspire не предоставил строку подключения к NATS.");
            await _application.ResourceNotifications.WaitForResourceAsync(
                "generator", KnownResourceStates.Finished, token);
            // Завершение генератора подтверждает приём пакета брокером;
            // отдельно ждём транзакцию импорта на сервере
            await using var context = CreateContext();
            while (!await context.ProcessedGenerationBatches.AnyAsync(token))
            {
                await Task.Delay(100, token);
            }
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_application is not null)
        {
            await _application.DisposeAsync();
            _application = null;
        }
        if (_builder is not null)
        {
            await _builder.DisposeAsync();
            _builder = null;
        }
    }
}
