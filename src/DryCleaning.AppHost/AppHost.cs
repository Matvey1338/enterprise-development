var builder = DistributedApplication.CreateBuilder(args);

// Контейнер MySQL и база данных химчистки
var mysql = builder.AddMySql("mysql");
var cleaningDb = mysql.AddDatabase("cleaning-db");

// Сервер API: строка подключения передаётся переменной окружения
// ConnectionStrings__cleaning-db; запуск ожидает готовности MySQL
builder.AddProject<Projects.DryCleaning_Api>("api")
    .WithReference(cleaningDb)
    .WaitFor(mysql);

builder.Build().Run();
