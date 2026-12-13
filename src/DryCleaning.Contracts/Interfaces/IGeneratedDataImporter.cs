using DryCleaning.Contracts.Generation;

namespace DryCleaning.Contracts.Interfaces;

/// <summary>
/// Импортёр пакетов сгенерированных данных: сохраняет пакет в базе данных сервера
/// </summary>
public interface IGeneratedDataImporter
{
    /// <summary>
    /// Импортирует пакет данных в базу в рамках одной транзакции
    /// </summary>
    /// <param name="batch">Пакет сгенерированных данных</param>
    /// <param name="cancellationToken">Токен отмены</param>
    /// <returns>true, если пакет импортирован; false, если пакет с таким
    /// идентификатором уже был обработан ранее</returns>
    public Task<bool> ImportAsync(GeneratedDataBatch batch, CancellationToken cancellationToken = default);
}
