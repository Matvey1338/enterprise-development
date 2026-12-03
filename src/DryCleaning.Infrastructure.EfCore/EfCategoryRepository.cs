using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Interfaces;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Репозиторий категорий изделий на основе Entity Framework Core
/// </summary>
/// <param name="context">Контекст базы данных химчистки</param>
public class EfCategoryRepository(CleaningDbContext context)
    : EfRepository<Category>(context), ICategoryRepository
{
    /// <inheritdoc/>
    protected override void CopyProperties(Category source, Category target)
    {
        target.Name = source.Name;
        target.RecommendedCleaningType = source.RecommendedCleaningType;
        target.CleaningPrice = source.CleaningPrice;
    }
}
