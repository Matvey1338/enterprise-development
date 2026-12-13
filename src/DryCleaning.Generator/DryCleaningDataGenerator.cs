using Bogus;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Domain.Enums;

namespace DryCleaning.Generator;

/// <summary>
/// Генератор связанных пакетов данных химчистки при помощи Bogus. При одном
/// и том же зерне и моменте времени генерирует одинаковые данные; идентификатор
/// пакета MessageId при этом каждый раз новый. Идентификаторы базы данных
/// не назначаются: ссылки между объектами пакета задаются индексами списков
/// </summary>
public sealed class DryCleaningDataGenerator
{
    /// <summary>
    /// Справочник категорий с рекомендуемым видом чистки и стоимостью;
    /// совпадает со стартовым справочником базы данных, чтобы сгенерированные
    /// категории сопоставлялись с уже существующими по названию
    /// </summary>
    private static readonly (string Name, CleaningType CleaningType, decimal Price)[] _categoryPool =
    [
        ("Верхняя одежда",  CleaningType.Dry,     1500m),
        ("Костюмы",         CleaningType.Dry,     950m),
        ("Платья",          CleaningType.Aqua,    800m),
        ("Рубашки",         CleaningType.Aqua,    350m),
        ("Брюки",           CleaningType.Dry,     450m),
        ("Ковры",           CleaningType.Wet,     2500m),
        ("Меховые изделия", CleaningType.Fur,     3200m),
        ("Кожаные изделия", CleaningType.Leather, 1900m),
        ("Шторы",           CleaningType.Wet,     1200m),
        ("Одеяла",          CleaningType.Wet,     1000m),
    ];

    /// <summary>
    /// Наименования принимаемых изделий
    /// </summary>
    private static readonly string[] _itemNames =
    [
        "Пальто", "Пуховик", "Куртка", "Пиджак", "Костюм", "Брюки классические",
        "Рубашка", "Платье вечернее", "Платье летнее", "Джинсы", "Юбка", "Свитер",
        "Ковёр", "Шторы", "Одеяло", "Шуба", "Дублёнка", "Плащ",
    ];

    /// <summary>
    /// Материалы изделий
    /// </summary>
    private static readonly string[] _materials =
    [
        "шерсть", "полушерсть", "кашемир", "хлопок", "шёлк", "деним", "синтепон",
        "норка", "мутон", "лён", "вискоза", "полиэстер", "замша", "кожа натуральная",
        "мех искусственный",
    ];

    private readonly Faker _faker;

    public DryCleaningDataGenerator(int? seed = null)
    {
        _faker = new Faker("ru");
        if (seed is not null)
        {
            _faker.Random = new Randomizer(seed.Value);
        }
    }

    /// <summary>
    /// Создаёт пакет данных: size категорий и клиентов, size * 2 изделий
    /// и заказов. Каждое изделие входит ровно в один заказ, заказ ссылается
    /// на клиента и изделие индексами списков пакета, даты приёма заказов
    /// распределены по последнему году относительно заданного момента
    /// </summary>
    /// <param name="size">Число генерируемых клиентов</param>
    /// <param name="now">Момент времени, относительно которого вычисляются даты приёма</param>
    public GeneratedDataBatch CreateBatch(int size, DateTime now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, GenerationProtocol.MaxItemsPerCollection / 2);

        var today = DateOnly.FromDateTime(now);
        var categories = new List<UpsertCategoryDto>(size);
        var clients = new List<UpsertClientDto>(size);
        var items = new List<UpsertItemDto>(size * 2);
        var orders = new List<UpsertOrderDto>(size * 2);

        for (var i = 0; i < size; i++)
        {
            var category = _faker.PickRandom(_categoryPool);
            categories.Add(new UpsertCategoryDto
            {
                Name = category.Name,
                RecommendedCleaningType = category.CleaningType,
                CleaningPrice = category.Price,
            });
            clients.Add(new UpsertClientDto
            {
                FullName = _faker.Name.FullName(),
                Phone = _faker.Phone.PhoneNumber("+7 (9##) ###-##-##"),
            });
        }

        for (var i = 0; i < size * 2; i++)
        {
            items.Add(new UpsertItemDto
            {
                Name = _faker.PickRandom(_itemNames),
                Material = _faker.PickRandom(_materials),
                CategoryId = _faker.Random.Int(0, size - 1),
            });
            orders.Add(new UpsertOrderDto
            {
                ClientId = _faker.Random.Int(0, size - 1),
                ItemId = i,
                ReceiptDate = today.AddDays(_faker.Random.Int(-365, 0)),
                CompletionTermDays = _faker.Random.Int(1, 30),
                Status = _faker.Random.Enum<OrderStatus>(),
            });
        }

        return new GeneratedDataBatch
        {
            MessageId = Guid.NewGuid(),
            Categories = categories,
            Clients = clients,
            Items = items,
            Orders = orders,
        };
    }
}
