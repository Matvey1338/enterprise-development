using DryCleaning.Domain.Interfaces;
using DryCleaning.Domain.Seeds;
using DryCleaning.Infrastructure.EfCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Tests;

/// <summary>
/// Набор репозиториев на Entity Framework Core поверх базы данных SQLite в памяти.
/// Каждый тест создаёт собственный набор, поэтому изменения данных
/// в одном тесте не влияют на другие
/// </summary>
/// <param name="Now">Момент времени, относительно которого построены данные</param>
/// <param name="Context">Контекст базы данных химчистки</param>
/// <param name="Categories">Репозиторий категорий</param>
/// <param name="Clients">Репозиторий клиентов</param>
/// <param name="Items">Репозиторий изделий</param>
/// <param name="Orders">Репозиторий заказов</param>
public sealed record EfSqliteSet(
    DateTime Now,
    CleaningDbContext Context,
    ICategoryRepository Categories,
    IClientRepository Clients,
    IItemRepository Items,
    IOrderRepository Orders)
{
    /// <summary>
    /// Дата, относительно которой построены тестовые данные
    /// </summary>
    public DateOnly ReferenceDate => DateOnly.FromDateTime(Now);
}

/// <summary>
/// Создаёт наборы репозиториев на SQLite в памяти со схемой, созданной EnsureCreated,
/// и данными генератора DryCleaningDataSeeder: тот же набор, что сеет миграция
/// SeedInitialData в MySQL. Идентификаторы сдвинуты на единицу и начинаются с 1,
/// как в миграции: значение 0 в автоинкрементной колонке означает отсутствие ключа,
/// и Entity Framework сгенерировал бы вместо него собственное значение
/// </summary>
public static class EfSqliteSetFactory
{
    /// <summary>
    /// Создаёт набор репозиториев с данными относительно указанного момента;
    /// по умолчанию — текущий момент
    /// </summary>
    /// <param name="now">Момент времени, относительно которого построены данные</param>
    public static EfSqliteSet Create(DateTime? now = null)
    {
        var moment = now ?? DateTime.Now;
        var data = DryCleaningDataSeeder.Create(moment);

        // Открытое соединение возвращает база данных SQLite в памяти;
        // она существует, пока соединение не закрыто
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        // Внешние ключи включаются явно: по умолчанию SQLite их не проверяет,
        // а репозитории рассчитывают на защиту Restrict из конфигураций сущностей
        using (var pragma = new SqliteCommand("PRAGMA foreign_keys = ON;", connection))
        {
            pragma.ExecuteNonQuery();
        }

        var options = new DbContextOptionsBuilder<CleaningDbContext>()
            .UseSqlite(connection)
            .Options;
        var context = new CleaningDbContext(options);
        context.Database.EnsureCreated();
        Seed(context, data);

        return new EfSqliteSet(
            moment,
            context,
            new EfCategoryRepository(context),
            new EfClientRepository(context),
            new EfItemRepository(context),
            new EfOrderRepository(context));
    }

    /// <summary>
    /// Заполняет базу данных данными генератора, сдвигая идентификаторы
    /// на единицу; связи между сущностями заданы навигациями, поэтому
    /// внешние ключи проставляются Entity Framework из навигаций
    /// </summary>
    /// <param name="context">Контекст базы данных</param>
    /// <param name="data">Данные генератора</param>
    private static void Seed(CleaningDbContext context, DryCleaningData data)
    {
        foreach (var category in data.Categories)
        {
            category.CategoryId += 1;
        }

        foreach (var client in data.Clients)
        {
            client.ClientId += 1;
        }

        foreach (var item in data.Items)
        {
            item.ItemId += 1;
        }

        foreach (var order in data.Orders)
        {
            order.OrderId += 1;
        }

        context.AddRange(data.Categories);
        context.AddRange(data.Clients);
        context.AddRange(data.Items);
        context.AddRange(data.Orders);
        context.SaveChanges();
    }
}
