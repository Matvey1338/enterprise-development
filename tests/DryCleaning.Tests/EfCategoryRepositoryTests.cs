using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Tests;

/// <summary>
/// CRUD-операции репозитория категорий на Entity Framework Core поверх SQLite:
/// присвоение идентификаторов, обновление, удаление и защита справочника
/// от удаления при связях с изделиями на уровне базы данных
/// </summary>
public sealed class EfCategoryRepositoryTests
{
    private readonly EfSqliteSet _ef = EfSqliteSetFactory.Create();

    [Fact]
    public async Task GetAll_ReturnsSeededCategoriesWithSequentialIds()
    {
        // Arrange + Act
        var categories = await _ef.Categories.GetAllAsync();

        // Assert: 10 засеянных категорий с идентификаторами 1..10
        Assert.Equal(10, categories.Count);
        Assert.Equal(Enumerable.Range(1, 10), categories.Select(c => c.CategoryId));
        Assert.Equal("Верхняя одежда", categories.First().Name);
    }

    [Fact]
    public async Task GetById_ReturnsCategoryAndNullForMissing()
    {
        // Arrange + Act
        var category = await _ef.Categories.GetByIdAsync(1);
        var missing = await _ef.Categories.GetByIdAsync(999);

        // Assert
        Assert.NotNull(category);
        Assert.Equal("Верхняя одежда", category.Name);
        Assert.Equal(CleaningType.Dry, category.RecommendedCleaningType);
        Assert.Equal(1500m, category.CleaningPrice);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Add_AssignsIdentifierContinuingAfterSeed()
    {
        // Arrange: максимальный занятый идентификатор 10, новый получит 11
        var category = new Category
        {
            CategoryId = 0,
            Name = "Головные уборы",
            RecommendedCleaningType = CleaningType.Fur,
            CleaningPrice = 700m,
        };

        // Act
        var added = await _ef.Categories.AddAsync(category);

        // Assert
        Assert.Equal(11, added.CategoryId);
        var fetched = await _ef.Categories.GetByIdAsync(11);
        Assert.Equal("Головные уборы", fetched!.Name);
        Assert.Equal(11, (await _ef.Categories.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_CopiesMutableProperties()
    {
        // Arrange
        var updated = new Category
        {
            CategoryId = 0,
            Name = "Верхняя одежда демисезонная",
            RecommendedCleaningType = CleaningType.Wet,
            CleaningPrice = 1800m,
        };

        // Act
        var result = await _ef.Categories.UpdateAsync(1, updated);

        // Assert: идентификатор сохраняется, свойства копируются
        Assert.True(result);
        var fetched = await _ef.Categories.GetByIdAsync(1);
        Assert.Equal("Верхняя одежда демисезонная", fetched!.Name);
        Assert.Equal(CleaningType.Wet, fetched.RecommendedCleaningType);
        Assert.Equal(1800m, fetched.CleaningPrice);
        Assert.Equal(10, (await _ef.Categories.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_MissingCategory_ReturnsFalse()
    {
        // Act
        var result = await _ef.Categories.UpdateAsync(999, new Category
        {
            CategoryId = 0,
            Name = "Несуществующая",
            RecommendedCleaningType = CleaningType.Dry,
            CleaningPrice = 100m,
        });

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task Delete_RemovesCategoryAndReturnsFalseForMissing()
    {
        // Arrange: все засеянные категории используются изделиями,
        // поэтому для удаления создаём свободную категорию
        var temp = await _ef.Categories.AddAsync(new Category
        {
            CategoryId = 0,
            Name = "Временная категория",
            RecommendedCleaningType = CleaningType.Aqua,
            CleaningPrice = 100m,
        });

        // Act
        var result = await _ef.Categories.DeleteAsync(temp.CategoryId);

        // Assert
        Assert.True(result);
        Assert.Null(await _ef.Categories.GetByIdAsync(temp.CategoryId));
        Assert.False(await _ef.Categories.DeleteAsync(temp.CategoryId));
        Assert.False(await _ef.Categories.DeleteAsync(999));
    }

    [Fact]
    public async Task Delete_CategoryReferencedByItem_ThrowsDbUpdateException()
    {
        // Arrange: категория 1 «Верхняя одежда» используется изделиями;
        // внешний ключ Items.Categories настроен с Restrict.
        // После сида контекст отслеживает все сущности; в приложении каждый запрос
        // получает собственный контекст и удаление приходит с чистым трекером,
        // поэтому чистим его, чтобы удаление дошло до базы данных
        _ef.Context.ChangeTracker.Clear();

        // Act + Assert: база данных отклоняет удаление связанной строки
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _ef.Categories.DeleteAsync(1));
    }
}
