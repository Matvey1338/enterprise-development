using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Enums;
using DryCleaning.Domain.Interfaces;
using DryCleaning.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Репозиторий заказов на основе Entity Framework Core.
/// Выполняет аналитические запросы средствами SQL, порядок строк,
/// зависящий от ФИО, совпадает с порядком StringComparer.Ordinal
/// </summary>
/// <param name="context">Контекст базы данных химчистки</param>
public class EfOrderRepository(CleaningDbContext context)
    : EfRepository<Order>(context), IOrderRepository
{
    /// <inheritdoc/>
    protected override IQueryable<Order> Query() =>
        Context.Orders
            .Include(order => order.Client)
            .Include(order => order.Item)
            .ThenInclude(item => item.Category);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Order>> GetInProcessingAsync()
    {
        var orders = await Query()
            .Where(order => order.Status == OrderStatus.InProcessing)
            .OrderBy(order => order.ReceiptDate)
            .AsNoTracking()
            .ToListAsync();
        return [.. orders];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ClientItemsCount>> GetTopClientsByItemsCountAsync(
        DateOnly from, DateOnly to, int count)
    {
        var counts = await Context.Orders
            .Where(order => order.ReceiptDate >= from && order.ReceiptDate <= to)
            .GroupBy(order => order.Client.ClientId)
            .Select(group => new { ClientId = group.Key, ItemsCount = group.Count() })
            .ToListAsync();

        var clientIds = counts.Select(result => result.ClientId).ToList();
        var clients = await Context.Clients
            .Where(client => clientIds.Contains(client.ClientId))
            .ToDictionaryAsync(client => client.ClientId);

        var top = counts
            .Select(result => new ClientItemsCount(clients[result.ClientId], result.ItemsCount))
            .OrderByDescending(result => result.ItemsCount)
            .ThenBy(result => result.Client.FullName, StringComparer.Ordinal)
            .Take(count);
        return [.. top];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Client>> GetClientsWithLongestProcessingAsync()
    {
        if (!await Context.Orders.AnyAsync())
        {
            return [];
        }

        var maxTermDays = await Context.Orders
            .MaxAsync(order => order.CompletionTermDays);

        var clientIds = await Context.Orders
            .Where(order => order.CompletionTermDays == maxTermDays)
            .Select(order => order.Client.ClientId)
            .Distinct()
            .ToListAsync();

        var clients = await Context.Clients
            .Where(client => clientIds.Contains(client.ClientId))
            .AsNoTracking()
            .ToListAsync();

        var ordered = clients
            .OrderBy(client => client.FullName, StringComparer.Ordinal);
        return [.. ordered];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<int, int>> GetCategoryOrdersCountsAsync(DateOnly since)
    {
        var counts = await Context.Orders
            .Where(order => order.ReceiptDate >= since)
            .GroupBy(order => order.Item.Category.CategoryId)
            .Select(group => new { CategoryId = group.Key, OrdersCount = group.Count() })
            .ToListAsync();
        return counts.ToDictionary(count => count.CategoryId, count => count.OrdersCount);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<int, decimal>> GetClientSpendingAsync()
    {
        var spending = await Context.Orders
            .Where(order => order.Status != OrderStatus.Cancelled)
            .GroupBy(order => order.Client.ClientId)
            .Select(group => new
            {
                ClientId = group.Key,
                Total = group.Sum(order => order.Item.Category.CleaningPrice),
            })
            .ToListAsync();
        return spending.ToDictionary(spent => spent.ClientId, spent => spent.Total);
    }

    /// <inheritdoc/>
    public async Task<bool> HasClientAsync(int clientId) =>
        await Context.Orders.AnyAsync(order => order.Client.ClientId == clientId);

    /// <inheritdoc/>
    public async Task<bool> HasItemAsync(int itemId) =>
        await Context.Orders.AnyAsync(order => order.Item.ItemId == itemId);

    /// <inheritdoc/>
    protected override void CopyProperties(Order source, Order target)
    {
        target.Client = source.Client;
        target.Item = source.Item;
        target.ReceiptDate = source.ReceiptDate;
        target.CompletionTermDays = source.CompletionTermDays;
        target.Status = source.Status;
    }
}
