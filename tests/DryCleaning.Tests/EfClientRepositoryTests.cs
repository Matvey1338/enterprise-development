using DryCleaning.Domain.Entities;

namespace DryCleaning.Tests;

/// <summary>
/// CRUD-операции репозитория клиентов на Entity Framework Core поверх SQLite:
/// присвоение идентификаторов, обновление и удаление
/// </summary>
public sealed class EfClientRepositoryTests
{
    private readonly EfSqliteSet _ef = EfSqliteSetFactory.Create();

    [Fact]
    public async Task GetAll_ReturnsSeededClientsWithSequentialIds()
    {
        // Arrange + Act
        var clients = await _ef.Clients.GetAllAsync();

        // Assert: 12 засеянных клиентов с идентификаторами 1..12
        Assert.Equal(12, clients.Count);
        Assert.Equal(Enumerable.Range(1, 12), clients.Select(c => c.ClientId));
        Assert.Equal("Иванов Иван Иванович", clients.First().FullName);
        Assert.Equal("+7 (912) 345-67-89", clients.First().Phone);
    }

    [Fact]
    public async Task GetById_ReturnsClientAndNullForMissing()
    {
        // Arrange + Act
        var client = await _ef.Clients.GetByIdAsync(2);
        var missing = await _ef.Clients.GetByIdAsync(999);

        // Assert
        Assert.NotNull(client);
        Assert.Equal("Петров Пётр Петрович", client.FullName);
        Assert.Null(missing);
    }

    [Fact]
    public async Task Add_AssignsIdentifierContinuingAfterSeed()
    {
        // Arrange: максимальный занятый идентификатор 12, новый получит 13
        var client = new Client
        {
            ClientId = 0,
            FullName = "Тестов Тест Тестович",
            Phone = "+7 (999) 999-99-99",
        };

        // Act
        var added = await _ef.Clients.AddAsync(client);

        // Assert
        Assert.Equal(13, added.ClientId);
        var fetched = await _ef.Clients.GetByIdAsync(13);
        Assert.Equal("Тестов Тест Тестович", fetched!.FullName);
        Assert.Equal(13, (await _ef.Clients.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_CopiesMutableProperties()
    {
        // Arrange
        var updated = new Client
        {
            ClientId = 0,
            FullName = "Иванов Иван Иванович (обновлён)",
            Phone = "+7 (999) 000-00-00",
        };

        // Act
        var result = await _ef.Clients.UpdateAsync(1, updated);

        // Assert: идентификатор сохраняется, свойства копируются
        Assert.True(result);
        var fetched = await _ef.Clients.GetByIdAsync(1);
        Assert.Equal("Иванов Иван Иванович (обновлён)", fetched!.FullName);
        Assert.Equal("+7 (999) 000-00-00", fetched.Phone);
        Assert.Equal(12, (await _ef.Clients.GetAllAsync()).Count);
    }

    [Fact]
    public async Task Update_MissingClient_ReturnsFalse()
    {
        // Act
        var result = await _ef.Clients.UpdateAsync(999, new Client
        {
            ClientId = 0,
            FullName = "Несуществующий",
            Phone = "+7 (000) 000-00-00",
        });

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task Delete_RemovesClientAndReturnsFalseForMissing()
    {
        // Arrange: все засеянные клиенты используются заказами,
        // поэтому для удаления создаём свободного клиента
        var temp = await _ef.Clients.AddAsync(new Client
        {
            ClientId = 0,
            FullName = "Временный клиент",
            Phone = "+7 (998) 888-88-88",
        });

        // Act
        var result = await _ef.Clients.DeleteAsync(temp.ClientId);

        // Assert
        Assert.True(result);
        Assert.Null(await _ef.Clients.GetByIdAsync(temp.ClientId));
        Assert.False(await _ef.Clients.DeleteAsync(temp.ClientId));
    }
}
