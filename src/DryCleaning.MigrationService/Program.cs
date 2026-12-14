using DryCleaning.Infrastructure.EfCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("cleaning-db")
                       ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:cleaning-db.");
builder.Services.AddDbContext<CleaningDbContext>(options =>
    options.UseMySQL(connectionString));

using var host = builder.Build();
await using var scope = host.Services.CreateAsyncScope();
var context = scope.ServiceProvider.GetRequiredService<CleaningDbContext>();
await context.Database.MigrateAsync();
