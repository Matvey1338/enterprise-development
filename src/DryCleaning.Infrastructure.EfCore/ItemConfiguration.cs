using DryCleaning.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Конфигурация сущности «Принятое изделие»: таблица Items
/// с теневым внешним ключом CategoryId на таблицу Categories
/// </summary>
public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.HasKey(item => item.ItemId);

        builder.Property(item => item.Name)
            .HasMaxLength(150);

        builder.Property(item => item.Material)
            .HasMaxLength(100);

        builder.HasOne(item => item.Category)
            .WithMany()
            .HasForeignKey("CategoryId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
