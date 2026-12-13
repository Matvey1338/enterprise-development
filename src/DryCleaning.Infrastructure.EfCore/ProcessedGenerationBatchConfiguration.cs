using DryCleaning.Infrastructure.EfCore.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Конфигурация сущности-квитанции обработки пакетов: таблица ProcessedGenerationBatches.
/// Идентификатор пакета является первичным ключом и не генерируется базой данных,
/// поэтому повторная вставка той же квитанции невозможна
/// </summary>
public sealed class ProcessedGenerationBatchConfiguration : IEntityTypeConfiguration<ProcessedGenerationBatch>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ProcessedGenerationBatch> builder)
    {
        builder.ToTable("ProcessedGenerationBatches");
        builder.HasKey(batch => batch.Id);
        builder.Property(batch => batch.Id).ValueGeneratedNever();
        builder.Property(batch => batch.ProcessedAt);
    }
}
