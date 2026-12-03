using DryCleaning.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Конфигурация сущности «Категория изделия»: таблица Categories
/// </summary>
public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.HasKey(category => category.CategoryId);

        builder.Property(category => category.Name)
            .HasMaxLength(100);

        builder.Property(category => category.RecommendedCleaningType)
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.Property(category => category.CleaningPrice)
            .HasPrecision(10, 2);
    }
}
