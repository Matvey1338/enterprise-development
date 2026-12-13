using DryCleaning.Contracts.Dto;

namespace DryCleaning.Contracts.Generation;

/// <summary>
/// Связанный пакет данных химчистки. Ссылки в DTO - индексы элементов
/// соответствующих списков внутри пакета, начиная с нуля: у заказа ClientId
/// и ItemId - индексы списков клиентов и изделий, у изделия CategoryId -
/// индекс списка категорий. Идентификаторы базы данных назначает только
/// сервер при сохранении пакета.
/// </summary>
public sealed record GeneratedDataBatch
{
    /// <summary>
    /// Уникальный идентификатор пакета: защита от повторной доставки -
    /// уже обработанный пакет не создаёт записи в базе данных
    /// </summary>
    public Guid MessageId { get; init; }

    /// <summary>
    /// Версия формата пакета; получатель принимает только поддерживаемую версию
    /// </summary>
    public int Version { get; init; } = 1;

    /// <summary>
    /// Категории изделий
    /// </summary>
    public IReadOnlyList<UpsertCategoryDto> Categories { get; init; } = [];

    /// <summary>
    /// Клиенты химчистки
    /// </summary>
    public IReadOnlyList<UpsertClientDto> Clients { get; init; } = [];

    /// <summary>
    /// Принятые изделия; CategoryId — индекс элемента списка Categories
    /// </summary>
    public IReadOnlyList<UpsertItemDto> Items { get; init; } = [];

    /// <summary>
    /// Заказы; ClientId и ItemId — индексы элементов списков Clients и Items
    /// </summary>
    public IReadOnlyList<UpsertOrderDto> Orders { get; init; } = [];
}
