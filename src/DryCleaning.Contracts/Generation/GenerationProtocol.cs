using System.Text.Json;
using System.Text.Json.Serialization;

namespace DryCleaning.Contracts.Generation;

/// <summary>
/// Имя subject NATS и формат JSON, общие для независимых отправителя
/// и получателя: генератор сериализует пакет, сервер разбирает его теми же
/// настройками. Никакой другой связи между приложениями нет
/// </summary>
public static class GenerationProtocol
{
    /// <summary>
    /// Subject основного потока пакетов по умолчанию
    /// </summary>
    public const string DefaultSubject = "drycleaning.generated.v1";

    /// <summary>
    /// Имя потока JetStream, в который публикуются пакеты;
    /// одинаково для отправителя и получателя
    /// </summary>
    public const string StreamName = "DRYCLEANING";

    /// <summary>
    /// Суффикс subject для пакетов, отклонённых сервером как некорректные
    /// </summary>
    public const string RejectedSubjectSuffix = ".rejected";

    /// <summary>
    /// Максимальное число записей в каждой коллекции пакета
    /// </summary>
    public const int MaxItemsPerCollection = 1000;

    /// <summary>
    /// Максимальный размер сообщения, байт
    /// </summary>
    public const int MaxMessageBytes = 1024 * 1024;

    /// <summary>
    /// Общие настройки JSON: перечисления сериализуются строками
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
