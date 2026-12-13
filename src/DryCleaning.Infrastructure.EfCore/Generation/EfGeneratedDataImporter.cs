using System.ComponentModel.DataAnnotations;
using DryCleaning.Application.Services;
using DryCleaning.Contracts.Dto;
using DryCleaning.Contracts.Generation;
using DryCleaning.Contracts.Interfaces;
using DryCleaning.Domain.Entities;
using DryCleaning.Infrastructure.EfCore.Entities;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Infrastructure.EfCore.Generation;

/// <summary>
/// Импорт пакетов сгенерированных данных через существующие сервисы приложения:
/// общая транзакция на весь пакет и защита от повторной доставки
/// по идентификатору пакета. Категории сопоставляются со справочником
/// по названию (существующие переиспользуются, отсутствующие добавляются),
/// клиенты, изделия и заказы создаются сервисами с переназначением ссылок
/// на идентификаторы базы данных. Сырые SQL-запросы не используются,
/// чтобы импорт одинаково работал на MySQL и на SQLite в тестах
/// </summary>
/// <param name="context">Контекст базы данных химчистки</param>
/// <param name="clients">Сервис клиентов</param>
/// <param name="items">Сервис изделий</param>
/// <param name="orders">Сервис заказов</param>
public sealed class EfGeneratedDataImporter(
    CleaningDbContext context,
    IClientService clients,
    IItemService items,
    IOrderService orders) : IGeneratedDataImporter
{
    /// <inheritdoc/>
    public async Task<bool> ImportAsync(GeneratedDataBatch batch, CancellationToken cancellationToken = default)
    {
        GeneratedDataValidator.Validate(batch);
        return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            context.ChangeTracker.Clear();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            // Квитанция об обработке: её отсутствие защищает от повторной
            // доставки того же сообщения, а первичный ключ — от двух
            // параллельных получателей одного пакета
            var alreadyProcessed = await context.ProcessedGenerationBatches
                .AnyAsync(receipt => receipt.Id == batch.MessageId, cancellationToken);
            if (alreadyProcessed)
            {
                return false;
            }

            // Категории справочника сопоставляются по названию: существующие
            // переиспользуются, отсутствующие добавляются
            var categoryIds = new List<int>();
            foreach (var dto in batch.Categories)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = dto.Name;
                var category = await context.Categories
                    .SingleOrDefaultAsync(category => category.Name == name, cancellationToken);
                if (category is null)
                {
                    category = new Category
                    {
                        CategoryId = 0,
                        Name = name,
                        RecommendedCleaningType = dto.RecommendedCleaningType
                            ?? throw new ValidationException("Не указан рекомендуемый вид чистки."),
                        CleaningPrice = dto.CleaningPrice
                            ?? throw new ValidationException("Не указана стоимость чистки."),
                    };
                    context.Categories.Add(category);
                    await context.SaveChangesAsync(cancellationToken);
                }

                categoryIds.Add(category.CategoryId);
            }

            var clientIds = new List<int>();
            foreach (var dto in batch.Clients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                clientIds.Add((await clients.AddClientAsync(dto)).ClientId);
            }

            var itemIds = new List<int>();
            foreach (var dto in batch.Items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                itemIds.Add((await items.AddItemAsync(new UpsertItemDto
                {
                    Name = dto.Name,
                    Material = dto.Material,
                    CategoryId = categoryIds[dto.CategoryId!.Value],
                })).ItemId);
            }

            foreach (var dto in batch.Orders)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await orders.AddOrderAsync(new UpsertOrderDto
                {
                    ClientId = clientIds[dto.ClientId!.Value],
                    ItemId = itemIds[dto.ItemId!.Value],
                    ReceiptDate = dto.ReceiptDate,
                    CompletionTermDays = dto.CompletionTermDays,
                    Status = dto.Status,
                });
            }

            // Квитанция добавляется последней в той же транзакции: только
            // полностью импортированный пакет помечается обработанным
            context.ProcessedGenerationBatches.Add(new ProcessedGenerationBatch
            {
                Id = batch.MessageId,
                ProcessedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }
}
