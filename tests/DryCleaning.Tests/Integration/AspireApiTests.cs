using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using DryCleaning.Infrastructure.EfCore;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Tests.Integration;

/// <summary>
/// Сквозные проверки живой цепочки AppHost: контейнеры MySQL и NATS, разовые
/// миграции, сервер API и генератор данных. Требуют запущенный Docker;
/// локально отключаются фильтром по категории Integration
/// </summary>
[Collection("Aspire")]
[Trait("Category", "Integration")]
public class AspireApiTests(AspireFixture fixture)
{
    private const int SeededCategories = 10;
    private const int SeededClients = 12;
    private const int SeededItems = 28;
    private const int SeededOrders = 28;

    /// <summary>
    /// Клиентов, изделий и заказов в пакете генератора: BatchSize по умолчанию
    /// и вдвое больше изделий и заказов
    /// </summary>
    private const int GeneratedClients = 10;
    private const int GeneratedItems = GeneratedClients * 2;

    /// <summary>
    /// Миграции применены разовой службой, пакет генератора импортирован
    /// через NATS в MySQL, сервер отвечает зелёным /health
    /// </summary>
    [Fact]
    public async Task AppHostShouldApplyMigrationsImportGeneratedBatchAndExposeHealthyApi()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = fixture.CreateHttpClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health", token)).StatusCode);
        await using var context = fixture.CreateContext();
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Equal(4, (await context.Database.GetAppliedMigrationsAsync(token)).Count());

        // Пакет генератора обработан ровно один раз: квитанция сохранена
        Assert.Single(await context.ProcessedGenerationBatches.ToListAsync(token));

        // Стартовые данные миграции SeedInitialData плюс один пакет генератора;
        // категории пакета совпадают со стартовым справочником по названиям
        Assert.Equal(SeededClients + GeneratedClients, await context.Clients.CountAsync(token));
        Assert.Equal(SeededItems + GeneratedItems, await context.Items.CountAsync(token));
        Assert.Equal(SeededOrders + GeneratedItems, await context.Orders.CountAsync(token));
        var names = await context.Categories.Select(category => category.Name).ToListAsync(token);
        Assert.Equal(SeededCategories, names.Count);
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    /// <summary>
    /// CRUD через живой HTTP сохраняется в MySQL: созданная запись получает
    /// идентификатор после засеянных строк, обновление видно отдельному
    /// соединению с базой данных
    /// </summary>
    [Theory]
    [InlineData("clients", "clientId", "fullName", "Изменено через Aspire", SeededClients)]
    [InlineData("categories", "categoryId", "name", "Изменено через Aspire", SeededCategories)]
    [InlineData("items", "itemId", "name", "Изменено через Aspire", SeededItems)]
    [InlineData("orders", "orderId", "status", "Completed", SeededOrders)]
    public async Task CrudShouldPersistThroughAspireApi(
        string resource, string idField, string field, string changedValue, int seededCount)
    {
        var token = TestContext.Current.CancellationToken;
        using var client = fixture.CreateHttpClient();
        var payload = ApiTests.CreatePayload(resource);

        // Тестовые полезные нагрузки адресуют несуществующие в MySQL записи —
        // заменяем ссылки на живые идентификаторы базы данных
        if (resource == "items")
        {
            payload["categoryId"] = 1;
        }
        if (resource == "orders")
        {
            payload["clientId"] = 1;
            payload["itemId"] = 1;
        }

        var created = await client.PostAsJsonAsync($"/api/{resource}", payload, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdDto = (await created.Content.ReadFromJsonAsync<JsonObject>(token))!;
        var id = createdDto[idField]!.GetValue<int>();
        Assert.True(id > seededCount);
        Assert.NotNull(created.Headers.Location);
        var url = $"/api/{resource}/{id}";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(created.Headers.Location, token)).StatusCode);
        try
        {
            payload[field] = changedValue;
            var updated = await client.PutAsJsonAsync(url, payload, token);
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
            var updatedDto = (await updated.Content.ReadFromJsonAsync<JsonObject>(token))!;
            Assert.Equal(id, updatedDto[idField]!.GetValue<int>());
            Assert.Equal(changedValue, updatedDto[field]!.GetValue<string>());

            // Отдельное соединение с базой доказывает, что изменения
            // сохранены в MySQL, а не только возвращены сервером
            await using var context = fixture.CreateContext();
            var storedValue = resource switch
            {
                "clients" => (await context.Clients.SingleAsync(item => item.ClientId == id, token)).FullName,
                "categories" => (await context.Categories.SingleAsync(item => item.CategoryId == id, token)).Name,
                "items" => (await context.Items.SingleAsync(item => item.ItemId == id, token)).Name,
                "orders" => (await context.Orders.SingleAsync(item => item.OrderId == id, token)).Status.ToString(),
                _ => throw new ArgumentOutOfRangeException(nameof(resource)),
            };
            Assert.Equal(changedValue, storedValue);
        }
        finally
        {
            Assert.Equal(HttpStatusCode.NoContent,
                (await client.DeleteAsync(url, token)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url, token)).StatusCode);
    }

    /// <summary>
    /// Удаление клиента с заказами отклоняется внешним ключом MySQL,
    /// а не только правилом сервиса
    /// </summary>
    [Fact]
    public async Task DeletingReferencedEntityShouldReturnConflictFromLiveDatabase()
    {
        var token = TestContext.Current.CancellationToken;
        using var client = fixture.CreateHttpClient();
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.DeleteAsync("/api/clients/1", token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync("/api/clients/1", token)).StatusCode);
    }
}
