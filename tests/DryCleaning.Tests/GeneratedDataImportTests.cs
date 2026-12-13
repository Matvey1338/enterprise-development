using System.ComponentModel.DataAnnotations;
using DryCleaning.Application.Services;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Contracts.Interfaces;
using DryCleaning.Domain.Interfaces;
using DryCleaning.Domain.Seeds;
using DryCleaning.Generator;
using DryCleaning.Infrastructure.EfCore;
using DryCleaning.Infrastructure.EfCore.Generation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DryCleaning.Tests;

/// <summary>
/// Импорт сгенерированных пакетов в базу данных: одна транзакция на пакет,
/// идемпотентность по идентификатору пакета, переназначение ссылок
/// на идентификаторы базы данных, откат при сбое базы данных
/// и отбраковка некорректных пакетов до касания базы данных
/// </summary>
public sealed class GeneratedDataImportTests
{
    private const int SeededCategories = 10;
    private const int SeededClients = 12;
    private const int SeededItems = 28;
    private const int SeededOrders = 28;

    private static DateTime Now => new(2026, 12, 14, 12, 0, 0);

    [Fact]
    public async Task ImportAsync_ImportsBatchAndRemapsReferences()
    {
        // Arrange
        await using var set = GenerationImportSetFactory.Create();
        var batch = new DryCleaningDataGenerator(55).CreateBatch(3, set.Now);
        var token = TestContext.Current.CancellationToken;

        // Act
        var imported = await set.ImportAsync(batch, token);

        // Assert: пакет импортирован, квитанция сохранена с идентификатором пакета
        Assert.True(imported);
        var receipt = await set.Context.ProcessedGenerationBatches.SingleAsync(token);
        Assert.Equal(batch.MessageId, receipt.Id);
        Assert.True(DateTime.UtcNow - receipt.ProcessedAt < TimeSpan.FromMinutes(5),
            "Квитанция должна содержать недавний момент обработки.");

        // Категории пакета сопоставлены по названию со стартовым справочником:
        // новые не добавлены, существующие переиспользованы
        Assert.Equal(SeededCategories, await set.Context.Categories.CountAsync(token));

        // Клиенты, изделия и заказы добавлены
        Assert.Equal(SeededClients + batch.Clients.Count, await set.Context.Clients.CountAsync(token));
        Assert.Equal(SeededItems + batch.Items.Count, await set.Context.Items.CountAsync(token));
        Assert.Equal(SeededOrders + batch.Orders.Count, await set.Context.Orders.CountAsync(token));

        // Ссылки заказов переназначены на идентификаторы базы данных:
        // клиент, изделие и категория изделия соответствуют записям пакета
        var orders = await set.Context.Orders
            .Include(order => order.Client)
            .Include(order => order.Item).ThenInclude(item => item.Category)
            .Where(order => order.OrderId > SeededOrders)
            .OrderBy(order => order.OrderId)
            .ToListAsync(token);
        Assert.Equal(batch.Orders.Count, orders.Count);
        for (var index = 0; index < batch.Orders.Count; index++)
        {
            var expected = batch.Orders[index];
            var actual = orders[index];
            Assert.Equal(
                batch.Clients[expected.ClientId!.Value].FullName, actual.Client.FullName);
            Assert.Equal(
                batch.Items[expected.ItemId!.Value].Name, actual.Item.Name);
            Assert.Equal(
                batch.Items[expected.ItemId!.Value].Material, actual.Item.Material);
            Assert.Equal(
                batch.Categories[batch.Items[expected.ItemId!.Value].CategoryId!.Value].Name,
                actual.Item.Category.Name);
            Assert.Equal(expected.ReceiptDate, actual.ReceiptDate);
            Assert.Equal(expected.CompletionTermDays, actual.CompletionTermDays);
            Assert.Equal(expected.Status, actual.Status);
        }
    }

    [Fact]
    public async Task ImportAsync_SecondImportOfSameBatch_ReturnsFalseAndKeepsData()
    {
        // Arrange
        await using var set = GenerationImportSetFactory.Create();
        var batch = new DryCleaningDataGenerator(55).CreateBatch(3, set.Now);
        var token = TestContext.Current.CancellationToken;

        // Act
        var first = await set.ImportAsync(batch, token);
        var second = await set.ImportAsync(batch, token);

        // Assert: повторная доставка того же пакета пропущена, данные не задвоены
        Assert.True(first);
        Assert.False(second);
        Assert.Equal(SeededClients + 3, await set.Context.Clients.CountAsync(token));
        Assert.Equal(SeededItems + 6, await set.Context.Items.CountAsync(token));
        Assert.Equal(SeededOrders + 6, await set.Context.Orders.CountAsync(token));
        Assert.Single(await set.Context.ProcessedGenerationBatches.ToListAsync(token));
    }

    [Fact]
    public async Task ImportAsync_WhenDatabaseFails_RollsBackBatchAndAllowsRetry()
    {
        // Arrange: сервис заказов имитирует сбой базы данных при добавлении
        // первого заказа — после импорта категорий, клиентов и изделий
        await using var failing = GenerationImportSetFactory.Create(configure: services =>
        {
            services.RemoveAll<IOrderService>();
            services.AddScoped<IOrderService, ThrowingOrderService>();
        });
        var batch = new DryCleaningDataGenerator(55).CreateBatch(3, failing.Now);
        var token = TestContext.Current.CancellationToken;

        // Act + Assert: сбой прерывает импорт, транзакция откатывает весь пакет
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => failing.ImportAsync(batch, token));
        Assert.Equal(SeededCategories, await failing.Context.Categories.CountAsync(token));
        Assert.Equal(SeededClients, await failing.Context.Clients.CountAsync(token));
        Assert.Equal(SeededItems, await failing.Context.Items.CountAsync(token));
        Assert.Equal(SeededOrders, await failing.Context.Orders.CountAsync(token));
        Assert.Empty(await failing.Context.ProcessedGenerationBatches.ToListAsync(token));

        // Повторная доставка после устранения сбоя импортирует пакет целиком
        await using var retry = GenerationImportSetFactory.Create(failing.Connection);
        Assert.True(await retry.ImportAsync(batch, token));
        Assert.Equal(SeededClients + 3, await retry.Context.Clients.CountAsync(token));
        Assert.Equal(SeededItems + 6, await retry.Context.Items.CountAsync(token));
        Assert.Equal(SeededOrders + 6, await retry.Context.Orders.CountAsync(token));
        Assert.Equal(batch.MessageId,
            (await retry.Context.ProcessedGenerationBatches.SingleAsync(token)).Id);
    }

    public static TheoryData<string, GeneratedDataBatch> InvalidBatches
    {
        get
        {
            var valid = new DryCleaningDataGenerator(55).CreateBatch(3, Now);
            var data = new TheoryData<string, GeneratedDataBatch>
            {
                { "пустой идентификатор пакета", valid with { MessageId = Guid.Empty } },
                { "неподдерживаемая версия протокола", valid with { Version = 2 } },
                { "пустая коллекция категорий", valid with { Categories = [] } },
                { "пустая коллекция заказов", valid with { Orders = [] } },
                { "пустая запись в коллекции клиентов", valid with { Clients = [valid.Clients[0], null!] } },
                {
                    "некорректный телефон клиента",
                    valid with
                    {
                        Clients = Replace(valid.Clients, 1, new UpsertClientDto
                        {
                            FullName = "Тестов Тест Тестович",
                            Phone = "не-телефон",
                        }),
                    }
                },
                {
                    "изделие ссылается на несуществующую категорию",
                    valid with
                    {
                        Items = Replace(valid.Items, 0, Copy(valid.Items[0], categoryId: valid.Categories.Count)),
                    }
                },
                {
                    "заказ ссылается на несуществующего клиента",
                    valid with
                    {
                        Orders = Replace(valid.Orders, 0, Copy(valid.Orders[0], clientId: valid.Clients.Count)),
                    }
                },
                {
                    "заказ ссылается на несуществующее изделие",
                    valid with
                    {
                        Orders = Replace(valid.Orders, 0, Copy(valid.Orders[0], itemId: valid.Items.Count)),
                    }
                },
            };

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(InvalidBatches))]
    public async Task ImportAsync_RejectsInvalidBatchBeforeTouchingDatabase(string reason, GeneratedDataBatch batch)
    {
        // Arrange
        await using var set = GenerationImportSetFactory.Create();
        var token = TestContext.Current.CancellationToken;

        // Act + Assert: некорректный пакет отбраковывается валидацией,
        // не создавая записей и квитанций в базе данных
        await Assert.ThrowsAsync<ValidationException>(() => set.ImportAsync(batch, token));
        var databaseUntouched =
            await set.Context.Categories.CountAsync(token) == SeededCategories
            && await set.Context.Clients.CountAsync(token) == SeededClients
            && await set.Context.Items.CountAsync(token) == SeededItems
            && await set.Context.Orders.CountAsync(token) == SeededOrders
            && !await set.Context.ProcessedGenerationBatches.AnyAsync(token);
        Assert.True(databaseUntouched,
            $"После отбраковки пакета ({reason}) база данных не изменилась.");
    }

    /// <summary>
    /// Заменяет элемент списка по индексу
    /// </summary>
    private static IReadOnlyList<T> Replace<T>(IReadOnlyList<T> list, int index, T value)
    {
        var copy = new List<T>(list);
        copy[index] = value;
        return copy;
    }

    private static UpsertItemDto Copy(UpsertItemDto item, int? categoryId = null) => new()
    {
        Name = item.Name,
        Material = item.Material,
        CategoryId = categoryId ?? item.CategoryId,
    };

    private static UpsertOrderDto Copy(
        UpsertOrderDto order, int? clientId = null, int? itemId = null) => new()
        {
            ClientId = clientId ?? order.ClientId,
            ItemId = itemId ?? order.ItemId,
            ReceiptDate = order.ReceiptDate,
            CompletionTermDays = order.CompletionTermDays,
            Status = order.Status,
        };

    /// <summary>
    /// Сервис заказов, имитирующий сбой базы данных при добавлении заказа
    /// </summary>
    private sealed class ThrowingOrderService : IOrderService
    {
        public Task<IReadOnlyList<OrderDto>> GetOrdersAsync() =>
            Task.FromResult<IReadOnlyList<OrderDto>>([]);

        public Task<OrderDto?> GetOrderAsync(int id) => Task.FromResult<OrderDto?>(null);

        public Task<OrderDto> AddOrderAsync(UpsertOrderDto order) =>
            throw new InvalidOperationException("Имитация сбоя базы данных.");

        public Task<OrderDto?> UpdateOrderAsync(int id, UpsertOrderDto order) =>
            Task.FromResult<OrderDto?>(null);

        public Task<bool> DeleteOrderAsync(int id) => Task.FromResult(false);

        public Task<IReadOnlyList<OrderDto>> GetInProcessingAsync() =>
            Task.FromResult<IReadOnlyList<OrderDto>>([]);
    }
}

/// <summary>
/// Набор для тестов импорта: сервисы приложения и импортёр поверх базы данных
/// SQLite в памяти, заполненной стартовыми данными химчистки
/// </summary>
/// <param name="Now">Момент времени, относительно которого построены данные</param>
/// <param name="Connection">Соединение с базой данных SQLite в памяти</param>
/// <param name="Context">Контекст базы данных для проверок</param>
/// <param name="Services">Поставщик сервисов с импортёром</param>
internal sealed record GenerationImportSet(
    DateTime Now,
    SqliteConnection Connection,
    CleaningDbContext Context,
    ServiceProvider Services) : IAsyncDisposable
{
    /// <summary>
    /// Импортирует пакет в новой области видимости, как это делает консьюмер
    /// </summary>
    public async Task<bool> ImportAsync(
        GeneratedDataBatch batch, CancellationToken cancellationToken = default)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IGeneratedDataImporter>()
            .ImportAsync(batch, cancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await Services.DisposeAsync();
}

/// <summary>
/// Создаёт наборы для тестов импорта на SQLite в памяти: контекст,
/// сервисы приложения и импортёр в одном поставщике сервисов
/// </summary>
internal static class GenerationImportSetFactory
{
    /// <summary>
    /// Создаёт набор с собственным соединением SQLite либо поверх указанного
    /// соединения — тогда используется уже созданная в нём база данных
    /// </summary>
    /// <param name="connection">Существующее соединение; null — создать новое</param>
    /// <param name="configure">Настройка коллекции сервисов поверх регистраций по умолчанию</param>
    public static GenerationImportSet Create(
        SqliteConnection? connection = null,
        Action<IServiceCollection>? configure = null)
    {
        var moment = new DateTime(2026, 12, 14, 12, 0, 0);

        if (connection is null)
        {
            connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();

            // Внешние ключи включаются явно: репозитории рассчитывают
            // на защиту Restrict из конфигураций сущностей
            using (var pragma = new SqliteCommand("PRAGMA foreign_keys = ON;", connection))
            {
                pragma.ExecuteNonQuery();
            }

            var data = DryCleaningDataSeeder.Create(moment);
            var options = new DbContextOptionsBuilder<CleaningDbContext>()
                .UseSqlite(connection)
                .Options;
            using (var context = new CleaningDbContext(options))
            {
                context.Database.EnsureCreated();
                Seed(context, data);
            }
        }

        var services = new ServiceCollection();
        services.AddDbContext<CleaningDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<ICategoryRepository, EfCategoryRepository>();
        services.AddScoped<IClientRepository, EfClientRepository>();
        services.AddScoped<IItemRepository, EfItemRepository>();
        services.AddScoped<IOrderRepository, EfOrderRepository>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IClientService, ClientService>();
        services.AddScoped<IItemService, ItemService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IGeneratedDataImporter, EfGeneratedDataImporter>();
        configure?.Invoke(services);
        var provider = services.BuildServiceProvider(validateScopes: true);

        var contextOptions = new DbContextOptionsBuilder<CleaningDbContext>()
            .UseSqlite(connection)
            .Options;
        return new GenerationImportSet(
            moment,
            connection,
            new CleaningDbContext(contextOptions),
            provider);
    }

    /// <summary>
    /// Заполняет базу данных данными генератора, сдвигая идентификаторы
    /// на единицу, как в миграции SeedInitialData
    /// </summary>
    private static void Seed(CleaningDbContext context, DryCleaningData data)
    {
        foreach (var category in data.Categories)
        {
            category.CategoryId += 1;
        }

        foreach (var client in data.Clients)
        {
            client.ClientId += 1;
        }

        foreach (var item in data.Items)
        {
            item.ItemId += 1;
        }

        foreach (var order in data.Orders)
        {
            order.OrderId += 1;
        }

        context.AddRange(data.Categories);
        context.AddRange(data.Clients);
        context.AddRange(data.Items);
        context.AddRange(data.Orders);
        context.SaveChanges();
    }
}
