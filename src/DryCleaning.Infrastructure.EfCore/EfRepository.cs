using DryCleaning.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Базовый репозиторий Entity Framework Core: доступ к DbSet сущности
/// с сохранением изменений после каждой операции записи
/// </summary>
/// <typeparam name="TEntity">Тип сущности</typeparam>
public abstract class EfRepository<TEntity>(CleaningDbContext context) : IRepository<TEntity>
    where TEntity : class
{
    /// <summary>
    /// Контекст базы данных химчистки
    /// </summary>
    protected CleaningDbContext Context { get; } = context;

    /// <summary>
    /// Запрос сущностей; переопределяется для подгрузки связанных данных
    /// </summary>
    protected virtual IQueryable<TEntity> Query() => Context.Set<TEntity>();

    /// <summary>
    /// Имя ключевого свойства сущности
    /// </summary>
    protected string KeyName =>
        Context.Model.FindEntityType(typeof(TEntity))?.FindPrimaryKey()?.Properties[0].Name
        ?? throw new InvalidOperationException("У сущности отсутствует ключ.");

    /// <inheritdoc/>
    public async Task<IReadOnlyList<TEntity>> GetAllAsync()
    {
        var entities = await Query()
            .AsNoTracking()
            .ToListAsync();
        return [.. entities];
    }

    /// <inheritdoc/>
    public async Task<TEntity?> GetByIdAsync(int id) =>
        await Query().FirstOrDefaultAsync(entity => EF.Property<int>(entity, KeyName) == id);

    /// <inheritdoc/>
    public async Task<TEntity> AddAsync(TEntity entity)
    {
        Context.Add(entity);
        await Context.SaveChangesAsync();
        return entity;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(int id, TEntity entity)
    {
        var existing = await Context.Set<TEntity>().FindAsync(id);
        if (existing is null)
        {
            return false;
        }

        CopyProperties(entity, existing);
        await Context.SaveChangesAsync();
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(int id)
    {
        var existing = await Context.Set<TEntity>().FindAsync(id);
        if (existing is null)
        {
            return false;
        }

        Context.Remove(existing);
        await Context.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// Копирует изменяемые свойства, сохраняя идентификатор и ссылки существующего объекта
    /// </summary>
    protected abstract void CopyProperties(TEntity source, TEntity target);
}
