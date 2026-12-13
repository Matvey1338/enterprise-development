using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Enums;

namespace DryCleaning.Tests;

/// <summary>
/// Репозиторий заказов на Entity Framework Core поверх SQLite:
/// CRUD-операции с подгрузкой связей и пять аналитических запросов
/// на эталонных данных генератора
/// </summary>
public sealed class EfOrderRepositoryTests
{
    private readonly EfSqliteSet _ef = EfSqliteSetFactory.Create();

    // Заданный период топа клиентов: [опорная дата - 100; опорная дата - 41], как в сервисных тестах
    private DateOnly PeriodFrom => _ef.ReferenceDate.AddDays(-100);
    private DateOnly PeriodTo => _ef.ReferenceDate.AddDays(-41);

    private Task<Order> AddOrderAsync(Client client, Item item, OrderStatus status) =>
        _ef.Orders.AddAsync(new Order
        {
            OrderId = 0,
            Client = client,
            Item = item,
            ReceiptDate = _ef.ReferenceDate,
            CompletionTermDays = 3,
            Status = status,
        });

    [Fact]
    public async Task GetAll_ReturnsSeededOrdersWithRelations()
    {
        // Arrange + Act
        var orders = await _ef.Orders.GetAllAsync();

        // Assert: 28 засеянных заказов с идентификаторами 1..28,
        // запрос репозитория подгружает клиента, изделие и его категорию
        Assert.Equal(28, orders.Count);
        Assert.Equal(Enumerable.Range(1, 28), orders.Select(o => o.OrderId));
        Assert.All(orders, order =>
        {
            Assert.NotNull(order.Client.FullName);
            Assert.NotNull(order.Item.Name);
            Assert.NotNull(order.Item.Category.Name);
        });
    }

    [Fact]
    public async Task GetById_ReturnsOrderWithRelationsAndNullForMissing()
    {
        // Arrange + Act
        var order = await _ef.Orders.GetByIdAsync(1);
        var missing = await _ef.Orders.GetByIdAsync(999);

        // Assert: клиент, изделие и категория доступны у заказа 1
        Assert.NotNull(order);
        Assert.Equal("Иванов Иван Иванович", order.Client.FullName);
        Assert.Equal("Пальто", order.Item.Name);
        Assert.Equal("Верхняя одежда", order.Item.Category.Name);
        Assert.Equal(_ef.ReferenceDate.AddDays(-42), order.ReceiptDate);
        Assert.Equal(5, order.CompletionTermDays);
        Assert.Equal(OrderStatus.Issued, order.Status);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Add_AssignsIdentifierWithoutDuplicatingReferences()
    {
        // Arrange: клиент и изделие загружаются через репозитории — как в сервисах;
        // связные сущности отслеживаются контекстом и не вставляются повторно
        var client = (await _ef.Clients.GetByIdAsync(1))!;
        var item = (await _ef.Items.GetByIdAsync(1))!;

        // Act
        var added = await AddOrderAsync(client, item, OrderStatus.Accepted);

        // Assert: новый заказ получает идентификатор 29, клиент не дублируется
        Assert.Equal(29, added.OrderId);
        Assert.Equal(29, (await _ef.Orders.GetAllAsync()).Count);
        Assert.Equal(12, (await _ef.Clients.GetAllAsync()).Count);
        Assert.Equal(28, (await _ef.Items.GetAllAsync()).Count);
        var fetched = await _ef.Orders.GetByIdAsync(29);
        Assert.Equal("Иванов Иван Иванович", fetched!.Client.FullName);
        Assert.Equal("Пальто", fetched.Item.Name);
    }

    [Fact]
    public async Task Update_CopiesReferencesAndMutableProperties()
    {
        // Arrange: переводим заказ к другому клиенту и изделию
        var client = (await _ef.Clients.GetByIdAsync(2))!;
        var item = (await _ef.Items.GetByIdAsync(2))!;
        var updated = new Order
        {
            OrderId = 0,
            Client = client,
            Item = item,
            ReceiptDate = _ef.ReferenceDate.AddDays(-10),
            CompletionTermDays = 9,
            Status = OrderStatus.InProcessing,
        };

        // Act
        var result = await _ef.Orders.UpdateAsync(1, updated);

        // Assert
        Assert.True(result);
        var fetched = await _ef.Orders.GetByIdAsync(1);
        Assert.Equal("Петров Пётр Петрович", fetched!.Client.FullName);
        Assert.Equal("Пиджак", fetched.Item.Name);
        Assert.Equal(_ef.ReferenceDate.AddDays(-10), fetched.ReceiptDate);
        Assert.Equal(9, fetched.CompletionTermDays);
        Assert.Equal(OrderStatus.InProcessing, fetched.Status);
        Assert.Equal(28, (await _ef.Orders.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_MissingOrder_ReturnsFalse()
    {
        // Act
        var result = await _ef.Orders.UpdateAsync(999, new Order
        {
            OrderId = 0,
            Client = (await _ef.Clients.GetByIdAsync(1))!,
            Item = (await _ef.Items.GetByIdAsync(1))!,
            ReceiptDate = _ef.ReferenceDate,
            CompletionTermDays = 3,
            Status = OrderStatus.Accepted,
        });

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task Delete_RemovesOrderAndReturnsFalseForMissing()
    {
        // Act: заказы ни на кого не ссылаются — любой можно удалить
        var result = await _ef.Orders.DeleteAsync(28);

        // Assert
        Assert.True(result);
        Assert.Null(await _ef.Orders.GetByIdAsync(28));
        Assert.False(await _ef.Orders.DeleteAsync(28));
        Assert.Equal(27, (await _ef.Orders.GetAllAsync()).Count);
    }

    [Fact]
    public async Task GetInProcessing_ReturnsOrdersSortedByReceiptDate()
    {
        // Arrange: в обработке четыре заказа - 16 (-1 день), 17 (-12),
        // 18 (-15), 19 (-20) от опорной даты

        // Act
        var result = await _ef.Orders.GetInProcessingAsync();

        // Assert: сортировка по дате приёма по возрастанию
        Assert.Equal([19, 18, 17, 16], result.Select(o => o.OrderId).ToArray());
        Assert.All(result, order => Assert.Equal(OrderStatus.InProcessing, order.Status));
        Assert.Equal(result.OrderBy(o => o.ReceiptDate).ToArray(), result.ToArray());
    }

    [Fact]
    public async Task GetTopClientsByItemsCount_ReturnsExpectedTop5()
    {
        // Act
        var result = await _ef.Orders.GetTopClientsByItemsCountAsync(PeriodFrom, PeriodTo, 5);

        // Assert: Иванов - 4, Петров - 3, Сидорова - 3, Кузнецов - 2, Смирнова - 2;
        // при равенстве числа изделий клиенты упорядочиваются по ФИО
        Assert.Equal(5, result.Count);
        Assert.Equal(
            ["Иванов Иван Иванович", "Петров Пётр Петрович", "Сидорова Анна Сергеевна",
             "Кузнецов Алексей Владимирович", "Смирнова Елена Андреевна"],
            result.Select(c => c.Client.FullName).ToArray());
        Assert.Equal([4, 3, 3, 2, 2], result.Select(c => c.ItemsCount).ToArray());
    }

    [Fact]
    public async Task GetTopClientsByItemsCount_PeriodBoundsAreIncluded()
    {
        // Arrange: заказы на границах периода: Иванова (-100, заказ 4) и Петрова (-41, заказ 7)

        // Act
        var result = await _ef.Orders.GetTopClientsByItemsCountAsync(PeriodFrom, PeriodTo, 12);

        // Assert: клиенты с изделиями в периоде присутствуют в полном списке;
        // Васильев сдал в периоде одно изделие (заказ 15)
        var byName = result.ToDictionary(c => c.Client.FullName, c => c.ItemsCount);
        Assert.Equal(4, byName["Иванов Иван Иванович"]);
        Assert.Equal(3, byName["Петров Пётр Петрович"]);
        Assert.Equal(1, byName["Васильев Дмитрий Николаевич"]);
        Assert.Equal(6, result.Count);
    }

    [Fact]
    public async Task GetClientsWithLongestProcessing_ReturnsClientsOfMaxTermOrders()
    {
        // Arrange: максимальный срок - 14 дней - у заказов 18, 19 и 23;
        // клиенты этих заказов: Морозова и Соловьёв, упорядочены по ФИО

        // Act
        var result = await _ef.Orders.GetClientsWithLongestProcessingAsync();

        // Assert
        Assert.Equal(
            ["Морозова Ольга Ивановна", "Соловьёв Игорь Олегович"],
            result.Select(c => c.FullName).ToArray());
        Assert.Equal([7, 12], result.Select(c => c.ClientId).ToArray());
    }

    [Fact]
    public async Task GetCategoryOrdersCounts_ReturnsCountsForLastYearOnly()
    {
        // Arrange: заказы старше года (22-28, кроме 20 и 21) не учитываются;
        // категории без заказов за год в результате отсутствуют

        // Act
        var result = await _ef.Orders.GetCategoryOrdersCountsAsync(_ef.ReferenceDate.AddYears(-1));

        // Assert: Верхняя одежда - 6, Костюмы - 5, Платья и Рубашки - по 3,
        // Брюки - 2, Ковры, Меховые и Кожаные - по 1; Шторы и Одеяла отсутствуют
        var expected = new Dictionary<int, int>
        {
            [1] = 6,
            [2] = 5,
            [3] = 3,
            [4] = 3,
            [5] = 2,
            [6] = 1,
            [7] = 1,
            [8] = 1,
        };
        Assert.Equal(expected, result);
        Assert.DoesNotContain(result, pair => pair.Key is 9 or 10);
    }

    [Fact]
    public async Task GetClientSpending_SumsPricesOfNonCancelledOrders()
    {
        // Act
        var result = await _ef.Orders.GetClientSpendingAsync();

        // Assert: траты Петрова - 6450, Иванова - 4750;
        // клиент с одним отменённым заказом (Фёдоров) в результате отсутствует
        Assert.Equal(6450m, result[2]);
        Assert.Equal(4750m, result[1]);
        Assert.Equal(11, result.Count);
        Assert.False(result.ContainsKey(8));
    }

    [Fact]
    public async Task HasClient_And_HasItem_ReflectOrderReferences()
    {
        // Arrange: клиент 1 и изделие 1 используются засеянными заказами;
        // свободные клиент и изделие заказами не используются
        var client = await _ef.Clients.AddAsync(new Client
        {
            ClientId = 0,
            FullName = "Временный клиент",
            Phone = "+7 (998) 888-88-88",
        });
        var item = await _ef.Items.AddAsync(new Item
        {
            ItemId = 0,
            Name = "Временное изделие",
            Material = "шерсть",
            Category = (await _ef.Categories.GetByIdAsync(1))!,
        });

        // Act + Assert
        Assert.True(await _ef.Orders.HasClientAsync(1));
        Assert.False(await _ef.Orders.HasClientAsync(client.ClientId));
        Assert.True(await _ef.Orders.HasItemAsync(1));
        Assert.False(await _ef.Orders.HasItemAsync(item.ItemId));
    }
}
