using System.ComponentModel.DataAnnotations;
using DryCleaning.Contracts.Generation;

namespace DryCleaning.Api.Generation;

/// <summary>
/// Настройки получателя пакетов сгенерированных данных из NATS
/// </summary>
public sealed class NatsConsumerOptions
{
    /// <summary>
    /// Имя потока JetStream с пакетами данных
    /// </summary>
    [Required]
    public string StreamName { get; init; } = GenerationProtocol.DefaultStreamName;

    /// <summary>
    /// Субъект NATS, из которого читаются пакеты данных
    /// </summary>
    [Required]
    public string SubjectName { get; init; } = GenerationProtocol.DefaultSubjectName;

    /// <summary>
    /// Субъект NATS, в который пересылаются отбракованные пакеты
    /// </summary>
    [Required]
    public string RejectedSubjectName { get; init; } = GenerationProtocol.DefaultRejectedSubjectName;

    /// <summary>
    /// Имя долговременного потребителя JetStream: хранит позицию чтения
    /// между перезапусками сервера
    /// </summary>
    [Required]
    public string ConsumerName { get; init; } = "drycleaning-importer";

    /// <summary>
    /// Пауза перед повторным подключением к NATS после сбоя, секунд
    /// </summary>
    [Range(1, 30)]
    public int RetryDelaySeconds { get; init; } = 2;

    /// <summary>
    /// Ожидание подтверждения пакета: неподтверждённое сообщение
    /// доставляется повторно, секунд
    /// </summary>
    [Range(5, 600)]
    public int AckWaitSeconds { get; init; } = 60;
}
