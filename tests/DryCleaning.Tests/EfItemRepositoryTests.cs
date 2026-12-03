using DryCleaning.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Tests;

/// <summary>
/// CRUD-операции репозитория изделий на Entity Framework Core поверх SQLite:
/// подгрузка категории, присвоение идентификаторов, обновление, удаление,
/// защита изделия от удаления при связях с заказами и проверка занятости категории
/// </summary>
public sealed class EfItemRepositoryTests
{
    private readonly EfSqliteSet _ef = EfSqliteSetFactory.Create();

    [Fact]
    public async Task GetAll_ReturnsSeededItemsWithSequentialIds()
    {
        // Arrange + Act
        var items = await _ef.Items.GetAllAsync();

        // Assert: 28 засеянных изделий с идентификаторами 1..28
        Assert.Equal(28, items.Count);
        Assert.Equal(Enumerable.Range(1, 28), items.Select(i => i.ItemId));
        Assert.Equal("Пальто", items.First().Name);
        Assert.Equal("шерсть", items.First().Material);
    }

    [Fact]
    public async Task GetById_IncludesCategory()
    {
        // Arrange + Act
        var item = await _ef.Items.GetByIdAsync(1);
        var missing = await _ef.Items.GetByIdAsync(999);

        // Assert: запрос репозитория подгружает категорию изделия
        Assert.NotNull(item);
        Assert.Equal("Пальто", item.Name);
        Assert.Equal("Верхняя одежда", item.Category.Name);
        Assert.Equal(1500m, item.Category.CleaningPrice);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Add_AssignsIdentifierContinuingAfterSeed()
    {
        // Arrange: максимальный занятый идентификатор 28, новый получит 29.
        // Категория загружается через репозиторий — как в сервисах, чтобы
        // Entity Framework не продублировал связанную сущность
        var category = await _ef.Categories.GetByIdAsync(1);
        var item = new Item
        {
            ItemId = 0,
            Name = "Берет",
            Material = "шерсть",
            Category = category!,
        };

        // Act
        var added = await _ef.Items.AddAsync(item);

        // Assert: категория не дублируется, новое изделие получает следующий идентификатор
        Assert.Equal(29, added.ItemId);
        Assert.Equal(10, (await _ef.Categories.GetAllAsync()).Count);
        var fetched = await _ef.Items.GetByIdAsync(29);
        Assert.Equal("Берет", fetched!.Name);
        Assert.Equal("Верхняя одежда", fetched.Category.Name);
    }

    [Fact]
    public async Task Update_CopiesPropertiesAndCategoryReference()
    {
        // Arrange: переводим изделие в другую категорию
        var newCategory = await _ef.Categories.GetByIdAsync(2);
        var updated = new Item
        {
            ItemId = 0,
            Name = "Пальто (обновлённое)",
            Material = "кашемир",
            Category = newCategory!,
        };

        // Act
        var result = await _ef.Items.UpdateAsync(1, updated);

        // Assert
        Assert.True(result);
        var fetched = await _ef.Items.GetByIdAsync(1);
        Assert.Equal("Пальто (обновлённое)", fetched!.Name);
        Assert.Equal("кашемир", fetched.Material);
        Assert.Equal(2, fetched.Category.CategoryId);
        Assert.Equal(28, (await _ef.Items.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_MissingItem_ReturnsFalse()
    {
        // Act
        var result = await _ef.Items.UpdateAsync(999, new Item
        {
            ItemId = 0,
            Name = "Несуществующее",
            Material = "шерсть",
            Category = (await _ef.Categories.GetByIdAsync(1))!,
        });

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task Delete_RemovesFreeItemAndReturnsFalseForMissing()
    {
        // Arrange: все засеянные изделия используются заказами,
        // поэтому для удаления создаём свободное изделие
        var category = await _ef.Categories.GetByIdAsync(1);
        var temp = await _ef.Items.AddAsync(new Item
        {
            ItemId = 0,
            Name = "Временное изделие",
            Material = "шерсть",
            Category = category!,
        });

        // Act
        var result = await _ef.Items.DeleteAsync(temp.ItemId);

        // Assert
        Assert.True(result);
        Assert.Null(await _ef.Items.GetByIdAsync(temp.ItemId));
        Assert.False(await _ef.Items.DeleteAsync(temp.ItemId));
        Assert.False(await _ef.Items.DeleteAsync(999));
    }

    [Fact]
    public async Task Delete_ItemReferencedByOrder_ThrowsDbUpdateException()
    {
        // Arrange: изделие 1 используется заказом 1;
        // внешний ключ Orders.Items настроен с Restrict.
        // Чистим трекер, как будто удаление приходит в новом запросе приложения,
        // чтобы конфликт внешнего ключа проверила база данных
        _ef.Context.ChangeTracker.Clear();

        // Act + Assert: база данных отклоняет удаление связанной строки
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _ef.Items.DeleteAsync(1));
    }

    [Fact]
    public async Task HasCategory_ReflectsReferencesOfItems()
    {
        // Arrange + Act: категория 1 используется засеянными изделиями,
        // новая категория без изделий - нет
        var free = await _ef.Categories.AddAsync(new Category
        {
            CategoryId = 0,
            Name = "Свободная категория",
            RecommendedCleaningType = DryCleaning.Domain.Enums.CleaningType.Aqua,
            CleaningPrice = 100m,
        });

        // Assert
        Assert.True(await _ef.Items.HasCategoryAsync(1));
        Assert.False(await _ef.Items.HasCategoryAsync(free.CategoryId));
    }
}
