using System.ComponentModel.DataAnnotations;

namespace DryCleaning.Generator;

/// <summary>
/// Настройки генератора данных
/// </summary>
public sealed class GeneratorOptions
{
    /// <summary>
    /// Число генерируемых клиентов в пакете
    /// (категорий и клиентов - по столько же, изделий и заказов - вдвое больше)
    /// </summary>
    [Range(1, 100, ErrorMessage = "Размер пакета должен быть от 1 до 100")]
    public int BatchSize { get; init; } = 10;

    /// <summary>
    /// Число отправляемых пакетов; ноль означает бесконечную генерацию
    /// </summary>
    [Range(0, int.MaxValue, ErrorMessage = "Число пакетов не может быть отрицательным")]
    public int BatchCount { get; init; } = 1;

    /// <summary>
    /// Пауза между пакетами, секунд
    /// </summary>
    [Range(0, 86400, ErrorMessage = "Интервал между пакетами не может быть отрицательным")]
    public int IntervalSeconds { get; init; } = 5;

    /// <summary>
    /// Зерно генератора для воспроизводимых данных; null - случайные данные
    /// </summary>
    public int? Seed { get; init; }
}
