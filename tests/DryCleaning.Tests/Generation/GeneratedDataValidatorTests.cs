using System.ComponentModel.DataAnnotations;
using DryCleaning.Application.Services;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Domain.Enums;

namespace DryCleaning.Tests.Generation;

/// <summary>
/// Проверки валидатора пакетов: некорректные пакеты отклоняются
/// до первой записи в базу данных
/// </summary>
public class GeneratedDataValidatorTests
{
    /// <summary>
    /// Минимальный корректный пакет: по одной записи в каждой коллекции
    /// со связями-индексами
    /// </summary>
    private static GeneratedDataBatch CreateValidBatch() => new()
    {
        MessageId = Guid.NewGuid(),
        Categories =
        [
            new UpsertCategoryDto
            {
                Name = "Верхняя одежда",
                RecommendedCleaningType = CleaningType.Dry,
                CleaningPrice = 1500m,
            },
        ],
        Clients =
        [
            new UpsertClientDto { FullName = "Иванов Иван Иванович", Phone = "+7 (912) 345-67-89" },
        ],
        Items =
        [
            new UpsertItemDto { Name = "Пальто", Material = "Шерсть", CategoryId = 0 },
        ],
        Orders =
        [
            new UpsertOrderDto
            {
                ClientId = 0,
                ItemId = 0,
                ReceiptDate = new DateOnly(2026, 12, 12),
                CompletionTermDays = 5,
                Status = OrderStatus.Accepted,
            },
        ],
    };

    [Fact]
    public void ValidBatchShouldPass()
    {
        GeneratedDataValidator.Validate(CreateValidBatch());
    }

    [Fact]
    public void NullBatchShouldFail()
    {
        Assert.Throws<ArgumentNullException>(() => GeneratedDataValidator.Validate(null!));
    }

    [Fact]
    public void EmptyMessageIdShouldFail()
    {
        var batch = CreateValidBatch() with { MessageId = Guid.Empty };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void UnsupportedVersionShouldFail()
    {
        var batch = CreateValidBatch() with { Version = 2 };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void EmptyCollectionShouldFail()
    {
        var batch = CreateValidBatch() with { Clients = [] };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void BrokenCategoryReferenceShouldFail()
    {
        var batch = CreateValidBatch() with
        {
            Items = [new UpsertItemDto { Name = "Пальто", Material = "Шерсть", CategoryId = 5 }],
        };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void BrokenOrderReferencesShouldFail()
    {
        var batch = CreateValidBatch() with
        {
            Orders =
            [
                new UpsertOrderDto
                {
                    ClientId = 3,
                    ItemId = 0,
                    ReceiptDate = new DateOnly(2026, 12, 12),
                    CompletionTermDays = 5,
                    Status = OrderStatus.Accepted,
                },
            ],
        };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void TooManyItemsShouldFail()
    {
        var items = Enumerable.Range(0, GenerationProtocol.MaxItemsPerCollection + 1)
            .Select(_ => new UpsertItemDto { Name = "Пальто", Material = "Шерсть", CategoryId = 0 })
            .ToArray();
        var batch = CreateValidBatch() with { Items = items };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }

    [Fact]
    public void InvalidDtoShouldFail()
    {
        var batch = CreateValidBatch() with
        {
            Clients = [new UpsertClientDto { FullName = string.Empty, Phone = "не номер" }],
        };
        Assert.Throws<ValidationException>(() => GeneratedDataValidator.Validate(batch));
    }
}
