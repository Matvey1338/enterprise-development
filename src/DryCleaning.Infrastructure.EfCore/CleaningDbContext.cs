using DryCleaning.Domain.Entities;
using DryCleaning.Infrastructure.EfCore.Entities;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Контекст базы данных химчистки: точка доступа к сущностям и их конфигурациям
/// </summary>
/// <param name="options">Параметры контекста: провайдер базы данных и строка подключения</param>
public sealed class CleaningDbContext(DbContextOptions<CleaningDbContext> options) : DbContext(options)
{
    /// <summary>Категории изделий (справочник)</summary>
    public DbSet<Category> Categories { get; set; } = null!;

    /// <summary>Клиенты химчистки</summary>
    public DbSet<Client> Clients { get; set; } = null!;

    /// <summary>Принятые изделия</summary>
    public DbSet<Item> Items { get; set; } = null!;

    /// <summary>Заказы</summary>
    public DbSet<Order> Orders { get; set; } = null!;

    /// <summary>Квитанции обработки пакетов сгенерированных данных</summary>
    public DbSet<ProcessedGenerationBatch> ProcessedGenerationBatches { get; set; } = null!;

    /// <summary>
    /// Применяет конфигурации сущностей из текущей сборки
    /// </summary>
    /// <param name="modelBuilder">Построитель модели данных</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CleaningDbContext).Assembly);
    }
}
