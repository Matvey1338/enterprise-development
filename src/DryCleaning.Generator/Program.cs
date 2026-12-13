using DryCleaning.Contracts.Generation;
using DryCleaning.Generator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<GeneratorOptions>()
    .BindConfiguration("Generator")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(provider => new DryCleaningDataGenerator(
    provider.GetRequiredService<IOptions<GeneratorOptions>>().Value.Seed));

builder.Services.AddSingleton(provider => new NatsBatchPublisher(
    builder.Configuration.GetConnectionString("nats")
        ?? throw new InvalidOperationException(
            "Не задана строка подключения к NATS (ConnectionStrings:nats). "
            + "Запустите генератор под оркестратором Aspire или задайте переменную окружения "
            + "ConnectionStrings__nats."),
    builder.Configuration["Nats:StreamName"] ?? GenerationProtocol.DefaultStreamName,
    builder.Configuration["Nats:SubjectName"] ?? GenerationProtocol.DefaultSubjectName,
    provider.GetRequiredService<ILogger<NatsBatchPublisher>>()));

builder.Services.AddHostedService<GeneratorWorker>();

await builder.Build().RunAsync();
