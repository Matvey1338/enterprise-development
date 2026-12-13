using System.ComponentModel.DataAnnotations;
using DryCleaning.Contracts.Generation;

namespace DryCleaning.Application.Services;

/// <summary>
/// Проверяет пакет сгенерированных данных до первого обращения к базе данных:
/// идентификатор и версию протокола, размеры коллекций, корректность записей
/// и ссылки между объектами пакета. Некорректный пакет отбраковывается,
/// не затрагивая базу данных
/// </summary>
public static class GeneratedDataValidator
{
    /// <summary>
    /// Проверяет пакет; при нарушении любого правила выбрасывает ValidationException
    /// </summary>
    /// <param name="batch">Пакет сгенерированных данных</param>
    public static void Validate(GeneratedDataBatch batch)
    {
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
    /// Проверяет коллекцию пакета: размер в пределах лимита протокола,
    /// каждая запись присутствует и проходит валидацию своих DTO
    /// </summary>
    private static void ValidateItems<T>(IReadOnlyList<T>? items)
    {
        if (items is null || items.Count is < 1 or > GenerationProtocol.MaxItemsPerCollection)
        {
            throw new ValidationException("В каждой коллекции должно быть от 1 до 1000 записей.");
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
    /// Проверяет ссылку на элемент списка пакета по индексу
    /// </summary>
    private static void ValidateReference(int? index, int count, string name)
    {
        if (index is null || index < 0 || index >= count)
        {
            throw new ValidationException($"В пакете не найдена связанная запись: {name}.");
        }
    }
}
