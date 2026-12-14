using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// Контейнер MySQL и база данных химчистки; пароль задаётся секретным
// параметром, чтобы он не менялся между запусками и не расходился
// с паролем, сохранённым в именованном томе
var password = builder.AddParameter("mysql-password", secret: true);
var mysql = builder.AddMySql("mysql", password: password);
var cleaningDb = mysql.AddDatabase("cleaning-db");

// В тестах данные живут только в контейнере и не используют рабочий том.
if (builder.Configuration.GetValue("UseVolumes", true))
{
    mysql.WithDataVolume("drycleaning-mysql-data");
}

// Разовая служба применяет отложенные миграции и завершается
var migrations = builder.AddProject<Projects.DryCleaning_MigrationService>("migrations")
    .WithReference(cleaningDb)
    .WaitFor(cleaningDb);

// Контейнер NATS с включённым JetStream: поток пакетов хранится в именованном томе
var nats = builder.AddNats("nats")
    .WithJetStream();

if (builder.Configuration.GetValue("UseVolumes", true))
{
    nats.WithDataVolume("drycleaning-nats-data");
}

// Сервер API: строки подключения передаются переменными окружения
// ConnectionStrings__cleaning-db и ConnectionStrings__nats; запуск ожидает
// готовности NATS и успешного завершения миграций, готовность сервера
// проверяется опросом /health
var api = builder.AddProject<Projects.DryCleaning_Api>("api")
    .WithReference(cleaningDb)
    .WithReference(nats)
    .WaitFor(nats)
    .WaitForCompletion(migrations)
    .WithHttpHealthCheck("/health");

// Генератор данных: публикует пакеты в NATS после готовности сервера API
builder.AddProject<Projects.DryCleaning_Generator>("generator")
    .WithReference(nats)
    .WaitFor(nats)
    .WaitFor(api);

builder.Build().Run();
