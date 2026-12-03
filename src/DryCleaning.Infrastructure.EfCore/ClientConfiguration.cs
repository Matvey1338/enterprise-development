using DryCleaning.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Конфигурация сущности «Клиент химчистки»: таблица Clients
/// </summary>
public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.HasKey(client => client.ClientId);

        builder.Property(client => client.FullName)
            .HasMaxLength(150);

        builder.Property(client => client.Phone)
            .HasMaxLength(30);
    }
}
