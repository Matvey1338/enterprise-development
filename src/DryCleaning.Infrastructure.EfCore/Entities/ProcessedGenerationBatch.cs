namespace DryCleaning.Infrastructure.EfCore.Entities;

/// <summary>
/// Квитанция обработки пакета сгенерированных данных: идентификатор пакета
/// сохраняется в одной транзакции с его данными и защищает от повторной
/// доставки того же сообщения
/// </summary>
public sealed class ProcessedGenerationBatch
{
    /// <summary>Идентификатор обработанного пакета</summary>
    public Guid Id { get; set; }

    /// <summary>Момент обработки пакета</summary>
    public DateTime ProcessedAt { get; set; }
}
