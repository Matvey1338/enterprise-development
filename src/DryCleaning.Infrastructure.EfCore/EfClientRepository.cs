using DryCleaning.Domain.Entities;
using DryCleaning.Domain.Interfaces;

namespace DryCleaning.Infrastructure.EfCore;

/// <summary>
/// Репозиторий клиентов химчистки на основе Entity Framework Core
/// </summary>
/// <param name="context">Контекст базы данных химчистки</param>
public class EfClientRepository(CleaningDbContext context)
    : EfRepository<Client>(context), IClientRepository
{
    /// <inheritdoc/>
    protected override void CopyProperties(Client source, Client target)
    {
        target.FullName = source.FullName;
        target.Phone = source.Phone;
    }
}
