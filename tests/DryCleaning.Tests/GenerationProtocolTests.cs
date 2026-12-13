using System.Text.Json;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Domain.Enums;

namespace DryCleaning.Tests;

/// <summary>
/// Протокол обмена пакетами генерации: сериализация пакета в JSON
/// и обратное восстановление без потерь
/// </summary>
public sealed class GenerationProtocolTests
{
    [Fact]
    public void Batch_RoundTripsThroughJson_WithoutLosses()
    {
        // Arrange
        var batch = CreateSampleBatch();

        // Act
        var json = JsonSerializer.Serialize(batch, GenerationProtocol.JsonOptions);
        var restored = JsonSerializer.Deserialize<GeneratedDataBatch>(json, GenerationProtocol.JsonOptions);

        // Assert: идентификатор пакета, версия и все четыре коллекции
        Assert.NotNull(restored);
        Assert.Equal(batch.MessageId, restored.MessageId);
        Assert.Equal(batch.Version, restored.Version);

        var category = Assert.Single(restored.Categories);
        Assert.Equal("Верхняя одежда", category.Name);
        Assert.Equal(CleaningType.Fur, category.RecommendedCleaningType);
        Assert.Equal(1200m, category.CleaningPrice);

        var client = Assert.Single(restored.Clients);
        Assert.Equal("Иванов Иван Иванович", client.FullName);
        Assert.Equal("+7 (912) 345-67-89", client.Phone);

        var item = Assert.Single(restored.Items);
        Assert.Equal("Шуба", item.Name);
        Assert.Equal("норка", item.Material);
        Assert.Equal(0, item.CategoryId);

        var order = Assert.Single(restored.Orders);
        Assert.Equal(0, order.ClientId);
        Assert.Equal(0, order.ItemId);
        Assert.Equal(new DateOnly(2026, 12, 14), order.ReceiptDate);
        Assert.Equal(5, order.CompletionTermDays);
        Assert.Equal(OrderStatus.InProcessing, order.Status);
    }

    [Fact]
    public void Json_UsesCamelCaseNamesAndStringEnums()
    {
        // Arrange
        var json = JsonSerializer.Serialize(CreateSampleBatch(), GenerationProtocol.JsonOptions);

        // Assert: имена свойств в camelCase, перечисления — строками
        Assert.Contains("\"messageId\"", json);
        Assert.Contains("\"receiptDate\"", json);
        Assert.Contains("\"InProcessing\"", json);
        Assert.DoesNotContain("\"MessageId\"", json);
    }

    [Fact]
    public void Json_WithIntegerEnumValue_IsRejected()
    {
        // Arrange: статус заказа передан числом - протокол требует строку
        const string json = """
            {
                "messageId": "6f2b6d1e-0e2a-4c1e-9d1e-1a2b3c4d5e6f",
                "version": 1,
                "orders": [
                    {
                        "clientId": 0,
                        "itemId": 0,
                        "receiptDate": "2026-12-14",
                        "completionTermDays": 5,
                        "status": 2
                    }
                ]
            }
            """;

        // Act + Assert
        Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<GeneratedDataBatch>(json, GenerationProtocol.JsonOptions));
    }

    [Fact]
    public void RejectedSubject_DiffersFromMainSubject()
    {
        // Arrange + Act + Assert: отбракованный пакет не должен попадать
        // под фильтры основного субъекта, иначе сервер обработает его повторно
        Assert.NotEqual(GenerationProtocol.DefaultSubjectName, GenerationProtocol.DefaultRejectedSubjectName);
        Assert.DoesNotContain(
            GenerationProtocol.DefaultRejectedSubjectName,
            GenerationProtocol.DefaultSubjectName);
    }

    private static GeneratedDataBatch CreateSampleBatch() => new()
    {
        MessageId = Guid.NewGuid(),
        Categories =
        [
            new UpsertCategoryDto
            {
                Name = "Верхняя одежда",
                RecommendedCleaningType = CleaningType.Fur,
                CleaningPrice = 1200m,
            },
        ],
        Clients =
        [
            new UpsertClientDto
            {
                FullName = "Иванов Иван Иванович",
                Phone = "+7 (912) 345-67-89",
            },
        ],
        Items =
        [
            new UpsertItemDto
            {
                Name = "Шуба",
                Material = "норка",
                CategoryId = 0,
            },
        ],
        Orders =
        [
            new UpsertOrderDto
            {
                ClientId = 0,
                ItemId = 0,
                ReceiptDate = new DateOnly(2026, 12, 14),
                CompletionTermDays = 5,
                Status = OrderStatus.InProcessing,
            },
        ],
    };
}
