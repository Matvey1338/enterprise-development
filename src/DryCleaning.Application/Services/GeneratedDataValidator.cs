using System.ComponentModel.DataAnnotations;
using DryCleaning.Contracts.Generation;

namespace DryCleaning.Application.Services;

/// <summary>
/// Проверяет пакет до первой записи в базу данных: идентификатор, версию,
/// ограничения протокола, корректность всех DTO и внутренних ссылок-индексов.
/// Валидатор живёт в серверном приложении: генератор его не видит и не может
/// использовать, поэтому сервер не доверяет содержимому пакета
/// </summary>
public static class GeneratedDataValidator
{
    /// <summary>
    /// Выполняет полную проверку пакета; при первом нарушении
    /// выбрасывает ValidationException
    /// </summary>
    /// <param name="batch">Пакет данных</param>
    public static void Validate(GeneratedDataBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.MessageId == Guid.Empty || batch.Version != 1)
        {
            throw new ValidationException("Не указан идентификатор пакета или не поддерживается его версия.");
        }

        ValidateItems(batch.Categories);
        ValidateItems(batch.Clients);
        ValidateItems(batch.Items);
        ValidateItems(batch.Orders);

        foreach (var item in batch.Items)
        {
            ValidateReference(item.CategoryId, batch.Categories.Count, "категория");
        }
        foreach (var order in batch.Orders)
        {
            ValidateReference(order.ClientId, batch.Clients.Count, "клиент");
            ValidateReference(order.ItemId, batch.Items.Count, "изделие");
        }
    }

    /// <summary>
    /// Проверяет коллекцию пакета: размер в пределах протокола,
    /// отсутствие пустых записей и корректность атрибутов каждого DTO
    /// </summary>
    private static void ValidateItems<T>(IReadOnlyList<T>? items)
    {
        if (items is null || items.Count is < 1 or > GenerationProtocol.MaxItemsPerCollection)
        {
            throw new ValidationException(
                $"В каждой коллекции пакета должно быть от 1 до {GenerationProtocol.MaxItemsPerCollection} записей.");
        }
        foreach (var item in items)
        {
            if (item is null)
            {
                throw new ValidationException("Пакет содержит пустую запись.");
            }
            Validator.ValidateObject(item, new ValidationContext(item), validateAllProperties: true);
        }
    }

    /// <summary>
    /// Проверяет ссылку-индекс: запись должна указывать на существующий
    /// элемент соответствующего списка пакета
    /// </summary>
    private static void ValidateReference(int? index, int count, string name)
    {
        if (index is null || index < 0 || index >= count)
        {
            throw new ValidationException($"В пакете не найдена связанная запись: {name}.");
        }
    }
}
