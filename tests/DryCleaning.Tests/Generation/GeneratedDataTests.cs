using System.Text.Json;
using DryCleaning.Application.Services;
using DryCleaning.Contracts.Generation;
using DryCleaning.Generator;

namespace DryCleaning.Tests.Generation;

/// <summary>
/// Проверки генератора пакетов: пакеты валидны, связаны между собой
/// и сериализуются форматом протокола без потерь
/// </summary>
public class GeneratedDataTests
{
    private static readonly DateTime _now = new(2026, 12, 12, 12, 0, 0);

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void GeneratorShouldProduceValidConnectedBatches(int size)
    {
        for (var seed = 0; seed < 10; seed++)
        {
            var batch = new DryCleaningDataGenerator(seed).CreateBatch(size, _now);
            GeneratedDataValidator.Validate(batch);

            Assert.NotEqual(Guid.Empty, batch.MessageId);
            Assert.Equal(1, batch.Version);
            Assert.Equal(size, batch.Categories.Count);
            Assert.Equal(size, batch.Clients.Count);
            Assert.Equal(size, batch.Items.Count);
            Assert.Equal(size * 2, batch.Orders.Count);

            // Названия категорий уникальны в пределах пакета
            Assert.Equal(size, batch.Categories.Select(category => category.Name).Distinct().Count());

            // Связи: индексы указывают на существующие элементы списков пакета
            Assert.All(batch.Items, item => Assert.InRange(item.CategoryId!.Value, 0, size - 1));
            Assert.All(batch.Orders, order => Assert.InRange(order.ClientId!.Value, 0, size - 1));
            Assert.All(batch.Orders, order => Assert.InRange(order.ItemId!.Value, 0, size - 1));

            // Даты приёма заказов — в последних 60 днях от момента генерации
            var today = DateOnly.FromDateTime(_now);
            Assert.All(batch.Orders, order => Assert.InRange(order.ReceiptDate!.Value.DayNumber,
                today.AddDays(-60).DayNumber, today.DayNumber));

            // Телефоны соответствуют формату, стоимость положительна и кратна 50
            Assert.All(batch.Clients, client => Assert.StartsWith("+7", client.Phone));
            Assert.All(batch.Categories, category => Assert.Equal(0m, category.CleaningPrice % 50m));

            // Сериализация форматом протокола сохраняет пакет без потерь
            var bytes = JsonSerializer.SerializeToUtf8Bytes(batch, GenerationProtocol.JsonOptions);
            Assert.True(bytes.Length <= GenerationProtocol.MaxMessageBytes);
            var restored = JsonSerializer.Deserialize<GeneratedDataBatch>(bytes, GenerationProtocol.JsonOptions)!;
            GeneratedDataValidator.Validate(restored);
            Assert.Equal(batch.MessageId, restored.MessageId);
            Assert.Equal(batch.Clients[0].FullName, restored.Clients[0].FullName);
        }
    }

    /// <summary>
    /// Один и тот же Seed воспроизводит одни и те же данные пакета
    /// </summary>
    [Fact]
    public void SameSeedShouldProduceSameData()
    {
        var first = new DryCleaningDataGenerator(42).CreateBatch(10, _now);
        var second = new DryCleaningDataGenerator(42).CreateBatch(10, _now);

        Assert.Equal(
            JsonSerializer.Serialize(first.Categories),
            JsonSerializer.Serialize(second.Categories));
        Assert.Equal(
            JsonSerializer.Serialize(first.Clients),
            JsonSerializer.Serialize(second.Clients));
        Assert.Equal(
            JsonSerializer.Serialize(first.Items),
            JsonSerializer.Serialize(second.Items));
        Assert.Equal(
            JsonSerializer.Serialize(first.Orders),
            JsonSerializer.Serialize(second.Orders));
    }

    /// <summary>
    /// Размер пакета ограничен сверху, как в настройках генератора
    /// </summary>
    [Fact]
    public void SizeAboveLimitShouldFail()
    {
        var generator = new DryCleaningDataGenerator(0);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => generator.CreateBatch(101, _now));
    }
}
