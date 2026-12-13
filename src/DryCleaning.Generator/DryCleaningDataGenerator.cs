using Bogus;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Domain.Enums;

namespace DryCleaning.Generator;

/// <summary>
/// Генерирует согласованные пакеты данных химчистки без доступа к API,
/// доменным классам и базе данных. Связи между записями задаются
/// индексами элементов списков пакета: заказ ссылается на клиента и изделие,
/// изделие - на категорию
/// </summary>
public sealed class DryCleaningDataGenerator
{
    /// <summary>
    /// Пары «название категории - рекомендуемый вид чистки»
    /// </summary>
    private static readonly (string Name, CleaningType Type)[] _categoryPool =
    [
        ("Верхняя одежда", CleaningType.Dry),
        ("Костюмы", CleaningType.Dry),
        ("Платья", CleaningType.Aqua),
        ("Рубашки", CleaningType.Aqua),
        ("Брюки", CleaningType.Dry),
        ("Ковры", CleaningType.Wet),
        ("Меховые изделия", CleaningType.Fur),
        ("Кожаные изделия", CleaningType.Leather),
        ("Шторы", CleaningType.Wet),
        ("Одеяла", CleaningType.Wet),
        ("Свитера", CleaningType.Dry),
        ("Джинсы", CleaningType.Wet),
    ];

    /// <summary>
    /// Наименования изделий
    /// </summary>
    private static readonly string[] _itemNames =
    [
        "Пальто", "Костюм", "Платье", "Рубашка", "Брюки",
        "Ковёр", "Шуба", "Куртка", "Шторы", "Одеяло", "Свитер", "Джинсы",
    ];

    /// <summary>
    /// Материалы изделий
    /// </summary>
    private static readonly string[] _materials =
    [
        "Шерсть", "Хлопок", "Лён", "Кожа", "Мех",
        "Синтетика", "Шёлк", "Драп", "Вискоза", "Полиэстер",
    ];

    private readonly Faker _faker;

    public DryCleaningDataGenerator(int? seed = null)
    {
        _faker = new Faker("ru");
        if (seed is { } value)
        {
            _faker.Random = new Randomizer(value);
        }
    }

    /// <summary>
    /// Создаёт связанный пакет: size категорий, size клиентов, size изделий
    /// и по два заказа на каждого клиента. Даты приёма заказов распределены
    /// по последним 60 дням относительно указанного момента времени
    /// </summary>
    /// <param name="size">Число записей каждой основной коллекции</param>
    /// <param name="now">Момент времени, относительно которого вычисляются даты</param>
    public GeneratedDataBatch CreateBatch(int size, DateTime now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, 100);
        var today = DateOnly.FromDateTime(now);

        var categories = new List<UpsertCategoryDto>();
        var clients = new List<UpsertClientDto>();
        var items = new List<UpsertItemDto>();
        var orders = new List<UpsertOrderDto>();

        for (var index = 0; index < size; index++)
        {
            var (name, type) = _categoryPool[index % _categoryPool.Length];
            categories.Add(new UpsertCategoryDto
            {
                // При размерах больше пула названия нумеруются и остаются уникальными
                Name = index < _categoryPool.Length
                    ? name
                    : $"{name} №{index / _categoryPool.Length + 1}",
                RecommendedCleaningType = type,
                CleaningPrice = Math.Round(_faker.Random.Decimal(300m, 5000m) / 50m) * 50m,
            });

            var male = _faker.Random.Bool();
            clients.Add(new UpsertClientDto
            {
                FullName = CreateName(male),
                Phone = _faker.Phone.PhoneNumber("+7 (9##) ###-##-##"),
            });

            items.Add(new UpsertItemDto
            {
                Name = _faker.PickRandom(_itemNames),
                Material = _faker.PickRandom(_materials),
                // Индекс элемента списка категорий пакета
                CategoryId = _faker.Random.Int(0, size - 1),
            });

            for (var order = 0; order < 2; order++)
            {
                orders.Add(new UpsertOrderDto
                {
                    // Индексы списков клиентов и изделий пакета
                    ClientId = index,
                    ItemId = _faker.Random.Int(0, size - 1),
                    ReceiptDate = today.AddDays(-_faker.Random.Int(0, 60)),
                    CompletionTermDays = _faker.Random.Int(1, 30),
                    Status = _faker.PickRandom(Enum.GetValues<OrderStatus>()),
                });
            }
        }

        return new GeneratedDataBatch
        {
            MessageId = Guid.NewGuid(),
            Version = 1,
            Categories = categories,
            Clients = clients,
            Items = items,
            Orders = orders,
        };
    }

    /// <summary>
    /// ФИО из фамилии и имени, согласованное с полом
    /// </summary>
    private string CreateName(bool male)
    {
        var nameGender = male ? Bogus.DataSets.Name.Gender.Male : Bogus.DataSets.Name.Gender.Female;
        return $"{_faker.Name.LastName(nameGender)} {_faker.Name.FirstName(nameGender)}";
    }
}