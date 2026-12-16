using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using DryCleaning.Contracts.Generation;
using DryCleaning.Generator;
using Microsoft.Extensions.Logging.Abstractions;

namespace DryCleaning.Tests;

/// <summary>
/// Генератор пакетов данных: пакеты валидны и связны, изделия согласованы
/// с категориями при любых размерах и зернах, генерация детерминирована
/// зерном и укладывается в лимиты протокола, публикатор повторяет попытки
/// при недоступном брокере
/// </summary>
public sealed class GeneratedDataTests
{
    private static DateTime Now => new(2026, 12, 14, 12, 0, 0);

    public static TheoryData<int, int> SizesAndSeeds
    {
        get
        {
            var data = new TheoryData<int, int>();
            foreach (var size in (int[])[1, 10, 100])
            {
                foreach (var seed in Enumerable.Range(0, 10))
                {
                    data.Add(size, seed);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(SizesAndSeeds))]
    public void CreateBatch_ProducesValidConnectedBatch(int size, int seed)
    {
        // Arrange
        var generator = new DryCleaningDataGenerator(seed);

        // Act
        var batch = generator.CreateBatch(size, Now);

        // Assert: пакет идентифицируется, версия протокола актуальна,
        // размеры коллекций соответствуют заданию
        Assert.NotEqual(Guid.Empty, batch.MessageId);
        Assert.Equal(1, batch.Version);
        Assert.Equal(size, batch.Categories.Count);
        Assert.Equal(size, batch.Clients.Count);
        Assert.Equal(size * 2, batch.Items.Count);
        Assert.Equal(size * 2, batch.Orders.Count);

        // Каждый элемент пакета проходит валидацию своих DTO
        Assert.All(batch.Categories, AssertIsValid);
        Assert.All(batch.Clients, AssertIsValid);
        Assert.All(batch.Items, AssertIsValid);
        Assert.All(batch.Orders, AssertIsValid);

        // Ссылки между объектами указывают на существующие элементы списков
        Assert.All(batch.Items, item => Assert.InRange(item.CategoryId!.Value, 0, size - 1));
        Assert.All(batch.Orders, order => Assert.InRange(order.ClientId!.Value, 0, size - 1));
        Assert.All(batch.Orders, order => Assert.InRange(order.ItemId!.Value, 0, size * 2 - 1));

        // Даты приёма заказов лежат в пределах последнего года
        var today = DateOnly.FromDateTime(Now);
        Assert.All(batch.Orders, order => Assert.InRange(
            order.ReceiptDate!.Value.DayNumber,
            today.AddDays(-365).DayNumber,
            today.DayNumber));
    }

    [Fact]
    public void CreateBatch_WithSameSeedAndMoment_ProducesSameData()
    {
        // Arrange
        var first = new DryCleaningDataGenerator(42).CreateBatch(10, Now);
        var second = new DryCleaningDataGenerator(42).CreateBatch(10, Now);

        // Assert: данные совпадают, но идентификатор пакета каждый раз новый
        Assert.NotEqual(first.MessageId, second.MessageId);
        Assert.Equal(
            JsonSerializer.Serialize(first with { MessageId = Guid.Empty }, GenerationProtocol.JsonOptions),
            JsonSerializer.Serialize(second with { MessageId = Guid.Empty }, GenerationProtocol.JsonOptions));
    }

    [Fact]
    public void CreateBatch_WithDifferentSeeds_ProducesDifferentData()
    {
        // Arrange
        var first = new DryCleaningDataGenerator(1).CreateBatch(10, Now);
        var second = new DryCleaningDataGenerator(2).CreateBatch(10, Now);

        // Assert
        Assert.NotEqual(
            JsonSerializer.Serialize(first with { MessageId = Guid.Empty }, GenerationProtocol.JsonOptions),
            JsonSerializer.Serialize(second with { MessageId = Guid.Empty }, GenerationProtocol.JsonOptions));
    }

    [Fact]
    public void CreateBatch_LargestBatch_FitsIntoMessageSizeLimit()
    {
        // Arrange: половина лимита коллекции - максимум для генератора
        var batch = new DryCleaningDataGenerator(0).CreateBatch(
            GenerationProtocol.MaxItemsPerCollection / 2, Now);

        // Act
        var body = JsonSerializer.SerializeToUtf8Bytes(batch, GenerationProtocol.JsonOptions);

        // Assert
        Assert.True(
            body.Length <= GenerationProtocol.MaxMessageBytes,
            $"Сериализованный пакет размером {body.Length} байт превышает лимит протокола.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(GenerationProtocol.MaxItemsPerCollection / 2 + 1)]
    public void CreateBatch_WithInvalidSize_Throws(int size)
    {
        // Arrange
        var generator = new DryCleaningDataGenerator(0);

        // Act + Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => generator.CreateBatch(size, Now));
    }

    [Fact]
    public void CreateBatch_GeneratesVariedClientNames()
    {
        // Arrange
        var batch = new DryCleaningDataGenerator(7).CreateBatch(100, Now);

        // Act
        var uniqueNames = batch.Clients.Select(client => client.FullName).Distinct().Count();

        // Assert: имена не сводятся к одному повторяющемуся значению
        Assert.True(
            uniqueNames > batch.Clients.Count / 2,
            $"Слишком мало уникальных ФИО: {uniqueNames} из {batch.Clients.Count}.");
    }

    [Theory]
    [MemberData(nameof(SizesAndSeeds))]
    public void CreateBatch_AssignsItemsToConsistentSets(int size, int seed)
    {
        // Arrange
        var generator = new DryCleaningDataGenerator(seed);

        // Act
        var batch = generator.CreateBatch(size, Now);

        // Assert: наименование и материал изделия принадлежат согласованному
        // набору категории, на которую ссылается изделие
        Assert.All(batch.Items, item =>
        {
            var category = batch.Categories[item.CategoryId!.Value].Name;
            var set = DryCleaningDataGenerator.ItemsByCategory[category];
            Assert.Contains(set, template => template.Name == item.Name);
            var materials = set.Single(template => template.Name == item.Name).Materials;
            Assert.Contains(item.Material, materials);
        });
    }

    [Fact]
    public void ConsistentItemSets_CoverEveryCategory()
    {
        // Справочник изделий согласован со справочником категорий: у каждой
        // категории есть набор изделий, лишних категорий в наборе нет
        Assert.All(
            DryCleaningDataGenerator.CategoryPool,
            category => Assert.NotEmpty(DryCleaningDataGenerator.ItemsByCategory[category.Name]));
        Assert.Equal(
            DryCleaningDataGenerator.CategoryPool.Select(category => category.Name).Distinct().Count(),
            DryCleaningDataGenerator.ItemsByCategory.Count);
    }

    [Fact]
    public void Generator_DoesNotReferenceServerAssemblies()
    {
        // Arrange: генератор - отдельное приложение и может ссылаться
        // только на библиотеку контрактов. Доменные модели не являются серверным
        // проектом и допускаются транзитивно через библиотеку контрактов
        string[] forbidden =
        [
            "DryCleaning.Api",
            "DryCleaning.Application",
            "DryCleaning.Infrastructure.InMemory",
            "DryCleaning.Infrastructure.EfCore",
            "DryCleaning.ServiceDefaults",
        ];

        // Act
        var referenced = typeof(DryCleaningDataGenerator).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToList();

        // Assert
        Assert.Empty(referenced.Intersect(forbidden));
    }

    [Fact]
    public async Task PublishAsync_WhenBrokerUnavailable_RetriesUntilCancelled()
    {
        // Arrange: публикатор обращается к закрытому порту и повторяет попытки,
        // пока не сработает отмена; мгновенный отказ означал бы отсутствие ретраев
        var publisher = new NatsBatchPublisher(
            "nats://localhost:1",
            GenerationProtocol.DefaultStreamName,
            GenerationProtocol.DefaultSubjectName,
            NullLogger<NatsBatchPublisher>.Instance);
        var batch = new DryCleaningDataGenerator(0).CreateBatch(1, Now);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(4));

        // Act + Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => publisher.PublishAsync(batch, cancellation.Token));
    }

    private static void AssertIsValid(object dto)
    {
        var results = new List<ValidationResult>();
        Assert.True(
            Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true),
            string.Join("; ", results.Select(result => result.ErrorMessage)));
    }
}
