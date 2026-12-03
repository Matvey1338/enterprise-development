using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Фабрика контекста для инструментов времени проектирования (dotnet ef):
/// нужна, потому что проект с контекстом — библиотека классов без узла приложения
/// Используется при создании и применении миграций
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CleaningDbContext>
{
    /// <summary>
    /// Создаёт контекст с провайдером MySQL. Строка подключения берётся
    /// из переменной окружения ConnectionStrings__cleaning-db — её же
    /// передаёт оркестратор Aspire серверу API; при отсутствии переменной
    /// используется строка для локальной разработки
    /// </summary>
    /// <param name="args">Аргументы инструментов времени проектирования</param>
    public CleaningDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__cleaning-db")
            ?? "Server=127.0.0.1;Port=3306;Database=cleaning-db;User=root;Password=pass;";

        var options = new DbContextOptionsBuilder<CleaningDbContext>()
            .UseMySQL(connectionString)
            .Options;

        return new CleaningDbContext(options);
    }
}
