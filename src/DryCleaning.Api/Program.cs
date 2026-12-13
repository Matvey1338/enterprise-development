using System.Text.Json.Serialization;
using DryCleaning.Api.Extensions;
using DryCleaning.Api.Infrastructure;
using DryCleaning.Infrastructure.EfCore;
using Microsoft.AspNetCore.HttpLogging;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod
                            | HttpLoggingFields.RequestPath
                            | HttpLoggingFields.ResponseStatusCode;
    options.CombineLogs = true;
});

builder.Services.AddRepositories(builder.Configuration);
builder.Services.AddApplicationServices();
builder.Services.AddGeneratedDataConsumer(builder.Configuration);

var app = builder.Build();

// Схема и начальные данные базы данных создаются отложенными миграциями.
// По умолчанию миграции применяются при каждом запуске; отключение
// используется только unit-тестами API, которые работают без базы данных
// на подменённых in-memory репозиториях
if (app.Configuration.GetValue("Database:MigrateAtStartup", true))
{
    await app.Services.MigrateCleaningDatabaseAsync();
}

app.MapDefaultEndpoints();
app.UseHttpLogging();
app.UseExceptionHandler();
app.MapOpenApi();
app.MapScalarApiReference();
app.MapControllers();

app.Run();