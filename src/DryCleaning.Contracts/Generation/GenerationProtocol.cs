using System.Text.Json;
using System.Text.Json.Serialization;

namespace DryCleaning.Contracts.Generation;

/// <summary>
/// Субъекты NATS и формат JSON, общие для независимых отправителя и получателя:
/// генератора данных и сервера
/// </summary>
public static class GenerationProtocol
{
    /// <summary>
    /// Субъект NATS, в который генератор публикует пакеты данных
    /// </summary>
    public const string DefaultSubjectName = "drycleaning.generated.v1";

    /// <summary>
    /// Субъект NATS для пакетов, отбракованных сервером: неверная версия протокола,
    /// некорректные данные и т.п. Не должен совпадать с основным субъектом и не
    /// должен попадать под фильтры потока JetStream, иначе отбракованный пакет
    /// будет обработан повторно
    /// </summary>
    public const string DefaultRejectedSubjectName = "drycleaning.generated.rejected.v1";

    /// <summary>
    /// Имя потока NATS JetStream, сохраняющего публикуемые пакеты
    /// </summary>
    public const string DefaultStreamName = "drycleaning";

    /// <summary>
    /// Максимальное число элементов в каждой коллекции пакета
    /// </summary>
    public const int MaxItemsPerCollection = 1000;

    /// <summary>
    /// Максимальный размер сериализованного пакета, байт
    /// </summary>
    public const int MaxMessageBytes = 1024 * 1024;

    /// <summary>
    /// Настройки сериализации JSON, общие для отправителя и получателя:
    /// имена в camelCase, перечисления передаются строками
    /// </summary>
    public static JsonSerializerOptions JsonOptions { get; } = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
