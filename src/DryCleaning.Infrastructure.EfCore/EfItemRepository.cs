using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Репозиторий принятых изделий на основе Entity Framework Core
/// </summary>
/// <param name="context">Контекст базы данных химчистки</param>
public class EfItemRepository(CleaningDbContext context)
    : EfRepository<Item>(context), IItemRepository
{
    /// <inheritdoc/>
    protected override IQueryable<Item> Query() =>
        Context.Items.Include(item => item.Category);

    /// <inheritdoc/>
    public async Task<bool> HasCategoryAsync(int categoryId) =>
        await Context.Items.AnyAsync(item => item.Category.CategoryId == categoryId);

    /// <inheritdoc/>
    protected override void CopyProperties(Item source, Item target)
    {
        target.Name = source.Name;
        target.Material = source.Material;
        target.Category = source.Category;
    }
}
