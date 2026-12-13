using DryCleaning.Contracts.Dto;

namespace DryCleaning.Contracts.Generation;

/// <summary>
/// Связанный пакет данных химчистки
/// </summary>
public sealed record GeneratedDataBatch
{
    /// <summary>
    /// Уникальный идентификатор пакета: защищает от повторной обработки
    /// при повторной доставке одного и того же пакета
    /// </summary>
    public Guid MessageId { get; init; }

    /// <summary>
    /// Версия протокола обмена
    /// </summary>
    public int Version { get; init; } = 1;

    /// <summary>
    /// Категории изделий (справочник)
    /// </summary>
    public IReadOnlyList<UpsertCategoryDto> Categories { get; init; } = [];

    /// <summary>
    /// Клиенты химчистки
    /// </summary>
    public IReadOnlyList<UpsertClientDto> Clients { get; init; } = [];

    /// <summary>
    /// Принятые изделия
    /// </summary>
    public IReadOnlyList<UpsertItemDto> Items { get; init; } = [];

    /// <summary>
    /// Заказы
    /// </summary>
    public IReadOnlyList<UpsertOrderDto> Orders { get; init; } = [];
}
