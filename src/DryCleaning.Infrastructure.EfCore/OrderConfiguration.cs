using DryCleaning.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Конфигурация сущности «Заказ»: таблица Orders
/// с теневыми внешними ключами ClientId и ItemId
/// </summary>
public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(order => order.OrderId);

        builder.Property(order => order.Status)
            .HasConversion<string>()
            .HasMaxLength(16);

        builder.HasOne(order => order.Client)
            .WithMany()
            .HasForeignKey("ClientId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(order => order.Item)
            .WithMany()
            .HasForeignKey("ItemId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
    }
}
