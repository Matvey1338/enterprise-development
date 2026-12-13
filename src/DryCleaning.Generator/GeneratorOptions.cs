using System.ComponentModel.DataAnnotations;

namespace DryCleaning.Generator;

/// <summary>
/// Настройки генератора из конфигурации приложения (секция Generator)
/// </summary>
public sealed class GeneratorOptions
{
    /// <summary>
    /// Число записей каждой основной коллекции в пакете
    /// </summary>
    [Range(1, 100)]
    public int BatchSize { get; init; } = 10;

    /// <summary>
    /// Число отправляемых пакетов; ноль — непрерывная генерация
    /// </summary>
    [Range(0, int.MaxValue)]
    public int BatchCount { get; init; } = 1;

    /// <summary>
    /// Пауза между пакетами, секунд
    /// </summary>
    [Range(0, 86400)]
    public int IntervalSeconds { get; init; } = 5;

    /// <summary>
    /// Начальное значение генератора случайных чисел; null - случайный набор
    /// </summary>
    public int? Seed { get; init; }
}
