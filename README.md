# Курс «Разработка корпоративных приложений». Тема: «Серверное приложение» — REST API предметной области и его тестирование

| Параметр | Значение |
|---|---|
| Автор | Ухтверов Матвей |
| Группа | 6412 |
| Вариант | 58 |
| Предметная область | Химчистка |

## Реализация

Объектная модель лабораторной работы № 1 развёрнута в серверное приложение на ASP.NET Core. Решение построено по принципам «чистой» архитектуры: зависимости направлены только внутрь, к Domain.

| Проект | Назначение |
|---|---|
| `DryCleaning.Domain` | Сущности, перечисления и интерфейсы репозиториев; не зависит от других проектов |
| `DryCleaning.Contracts` | DTO и интерфейсы сервисов: контракт API, общий для сервера и его клиентов |
| `DryCleaning.Application` | Сервисы предметной области: CRUD, пять аналитических запросов, бизнес-правила |
| `DryCleaning.Infrastructure.InMemory` | Реализации репозиториев на коллекциях в памяти с потокобезопасным доступом |
| `DryCleaning.Infrastructure.EfCore` | Репозитории на Entity Framework Core: контекст, конфигурации сущностей и миграции MySQL |
| `DryCleaning.Api` | Контроллеры, регистрации зависимостей и обработчик ошибок; точка входа |
| `DryCleaning.AppHost` | Оркестратор Aspire: контейнер MySQL и NATS, разовые миграции, запуск API и генератора с ожиданием готовности |
| `DryCleaning.MigrationService` | Разовая служба: применяет отложенные миграции к `cleaning-db` и завершается |
| `DryCleaning.Generator` | Приложение на Bogus: генерирует связанные пакеты данных и публикует их в NATS JetStream |
| `DryCleaning.ServiceDefaults` | Общие настройки хоста: телеметрия, health checks, логирование |
| `DryCleaning.Tests` | Модульные и интеграционные тесты (xunit.v3) |

Основное хранилище данных - MySQL: оркестратор Aspire поднимает контейнер MySQL, создаёт базу данных `cleaning-db` и передаёт серверу строку подключения переменной окружения `ConnectionStrings__cleaning-db`. Схема таблиц и начальные данные создаются миграциями Entity Framework Core, которые применяет разовая служба `DryCleaning.MigrationService` до старта сервера; повторные запуски пропускают уже применённые миграции, поэтому данные переживают перезапуски. Схему не меняет ни сервер API, ни генератор. Репозитории на Entity Framework Core регистрируются scoped вместе с контекстом `CleaningDbContext` и получают зависимости через конструктор. Дата приёма заказа хранится в колонке `date` и читается через конвертер значений DateOnly-DateTime: провайдер `MySql.EntityFrameworkCore` возвращает из такой колонки `DateTime`, поэтому миграция `ConvertReceiptDate` фиксирует изменение модели, не меняя схему.

При запуске без базы данных - локальная проверка без Aspire и интеграционные тесты - приложение `ApiTests` работает через `WebApplicationFactory` на подменённых in-memory репозиториях, засеиваемых генератором `DryCleaningDataSeeder`: 10 категорий, 12 клиентов, 28 изделий и 28 заказов. Даты приёма заказов вычисляются относительно даты, зафиксированной при создании набора, поэтому результаты тестов не зависят от дня запуска. Интерфейсы репозиториев остались точкой расширения: под них подключена доставка сгенерированных данных через брокер NATS, предметная логика не меняется.

## API

CRUD-операции каждой сущности и пять аналитических запросов:

| Метод и маршрут | Назначение |
|---|---|
| `GET /api/categories`, `POST /api/categories`, `GET /api/categories/{id}`, `PUT /api/categories/{id}`, `DELETE /api/categories/{id}` | CRUD категорий изделий |
| `GET /api/clients`, `POST /api/clients`, `GET /api/clients/{id}`, `PUT /api/clients/{id}`, `DELETE /api/clients/{id}` | CRUD клиентов |
| `GET /api/items`, `POST /api/items`, `GET /api/items/{id}`, `PUT /api/items/{id}`, `DELETE /api/items/{id}` | CRUD принятых изделий |
| `GET /api/orders`, `POST /api/orders`, `GET /api/orders/{id}`, `PUT /api/orders/{id}`, `DELETE /api/orders/{id}` | CRUD заказов |
| `GET /api/orders/in-processing` | Заказы, находящиеся в обработке, по дате приёма |
| `GET /api/clients/top-by-items?from&to&count` | Топ клиентов по числу сданных изделий за период |
| `GET /api/clients/longest-processing` | Клиенты с максимальным сроком обработки заказов |
| `GET /api/clients/top-spender` | Клиент с наибольшей суммой трат |
| `GET /api/categories/most-popular?count`, `GET /api/categories/least-popular?count` | Топ наиболее и наименее популярных категорий за последний год |

Идентификатор созданной сущности присваивается сервером и возвращается в заголовке `Location`; в MySQL идентификаторы продолжают автоинкремент после засеянных строк. Ошибки возвращаются в формате ProblemDetails: некорректные данные - 400, отсутствующая сущность - 404, удаление сущности, на которую ссылаются другие, - 409, непредвиденная ошибка - 500 без внутренних подробностей. Преобразование исключений выполняет `ApiExceptionHandler` (`IExceptionHandler`); валидация входных DTO - атрибутами `System.ComponentModel.DataAnnotations` и `IValidatableObject`, поэтому некорректный запрос отклоняется до обращения к предметной логике.

## Документация API

OpenAPI-документ генерируется автоматически и доступен по пути `/openapi/v1.json`. Интерактивный интерфейс Scalar открывается на `http://localhost:5080/scalar`: там перечислены все эндпоинты, схемы DTO с описанием полей и кодами ответов, а запросы можно отправлять прямо из браузера.

## Запуск

Через оркестратор Aspire - поднимает контейнер MySQL и NATS, разовую службу миграций, сервер API и генератор данных:

```bash
dotnet restore
dotnet user-secrets set "Parameters:mysql-password" "<your-local-password>" --project src/DryCleaning.AppHost
dotnet run --project src/DryCleaning.AppHost
```

Нужны .NET SDK 10 и Docker с поддержкой Linux-контейнеров. Ссылка входа в дашборд Aspire выводится в консоль оркестратора.

Порядок запуска: готовность MySQL → успешное завершение `migrations` → API (проверка `/health`) → генератор. Если миграция завершается ошибкой, API не запускается. В дашборде у ресурса `migrations` после успеха будет состояние `Finished`, у API - `Running` и успешная проверка `/health`. Строки подключения передаются переменными окружения `ConnectionStrings__cleaning-db` и `ConnectionStrings__nats` через `WithReference`; рабочий пароль в исходниках не хранится. Данные MySQL сохраняются в именованном Docker volume `drycleaning-mysql-data`, поток JetStream - в `drycleaning-nats-data`. Пароль задаётся секретным параметром `mysql-password` через user-secrets (команда выше); альтернатива для bash/zsh - `env 'Parameters__mysql-password=<password>' dotnet run --project src/DryCleaning.AppHost`. Для существующего тома задайте пароль, с которым база была создана: смена параметра не меняет пароль внутри MySQL.

С собственными MySQL и NATS (строки подключения задаются переменными окружения; пример для bash/zsh):

```bash
export ConnectionStrings__cleaning-db='Server=localhost;Port=3306;Database=cleaning-db;User=drycleaning;Password=<password>'
dotnet run --project src/DryCleaning.MigrationService
Nats__Enabled=false dotnet run --project src/DryCleaning.Api
# в другом терминале:
export ConnectionStrings__nats='nats://localhost:4222'
dotnet run --project src/DryCleaning.Generator -- --Generator:BatchSize=10 --Generator:BatchCount=3
```

API самостоятельно не меняет схему: перед его запуском примените миграции сервисом выше. В примере получатель NATS отключён флагом `Nats__Enabled=false` для отдельной проверки API; для полного запуска настройте NATS и генератор, как показано выше. Сервер стартует на `http://localhost:5080` (профиль `http` в `launchSettings.json`); статусы заказов передаются строками, например `"InProcessing"`.

## Модульные тесты

Тестовые данные готовит генератор `DryCleaningDataSeeder`: даты приёма заказов вычисляются относительно даты, зафиксированной при создании набора, поэтому результаты не зависят от дня запуска. Сервисные тесты работают через фикстуру `ServiceSet` поверх тех же репозиториев, что и сервер, с часами, синхронизированными с данными. Каждый запрос покрыт отдельным тестовым классом:

| Запрос | Тестовый класс |
|---|---|
| Заказы, находящиеся в обработке, упорядоченные по дате приёма | `OrdersInProcessingTests` |
| Топ-5 клиентов, сдавших больше всего изделий за заданный период | `TopClientsByItemsInPeriodTests` |
| Клиенты, чьи заказы обрабатывались дольше всего, упорядоченные по ФИО | `ClientsWithLongestProcessingTests` |
| Топ-5 наиболее и наименее популярных категорий изделий за последний год | `CategoryPopularityTests` |
| Клиент, потративший наибольшую сумму за весь период работы химчистки | `TopSpenderClientTests` |

CRUD-правила сервисов покрывают `CategoryServiceTests`, `ClientServiceTests`, `ItemServiceTests`, `OrderServiceTests` (присвоение идентификатора, валидация, ссылки на несуществующие сущности, запрет удаления используемых записей).

Репозитории на Entity Framework Core покрыты тестами на SQLite: фикстура `EfSqliteSet` поднимает базу данных SQLite в памяти, создаёт схему `EnsureCreated` и засеивает её тем же набором данных, что и миграция `SeedInitialData` в MySQL, — идентификаторы 1..N. `EfCategoryRepositoryTests`, `EfClientRepositoryTests`, `EfItemRepositoryTests` и `EfOrderRepositoryTests` проверяют присвоение идентификаторов после сида, копирование свойств при обновлении, подгрузку связей клиента, изделия и категории, запрет удаления используемых строк внешними ключами Restrict на уровне базы данных и все пять аналитических методов `EfOrderRepository` на эталонных данных. Тесты не требуют установленного MySQL и выполняются в CI вместе с остальными.

Интеграционные тесты `ApiTests` поднимают приложение через `WebApplicationFactory` и проверяют его по настоящему HTTP-контракту, без запущенного сервера: фабрика `InMemoryApiFactory` передаёт фиктивную строку подключения, EF-репозитории заменяются на in-memory, получатель NATS выключается флагом `Nats:Enabled`, поэтому приложение не требует внешних сервисов. Проверяются полный жизненный цикл CRUD (201 → 200 → 204 → 404), отклонение отсутствующих и некорректных полей без изменения хранилища, конфликт 409 при удалении связанных сущностей, безопасное сообщение ProblemDetails при 500, эталонные результаты всех пяти аналитических запросов и соответствие OpenAPI-документа контракту (серверные поля отсутствуют в схемах запросов, каждая операция объявляет ответ 500).

Принятые допущения:

- длительность обработки заказа определяется его сроком выполнения (`CompletionTermDays`), так как фактическая дата завершения в предметной области не хранится;
- категории без заказов за последний год считаются наименее популярными (0 заказов);
- отменённые заказы не оплачиваются и не учитываются в сумме трат клиентов.

## Структура решения

```text
enterprise-development/
├── .github/
│   └── workflows/
│       └── tests.yml
├── DryCleaning.slnx
├── README.md
├── src/
│   ├── DryCleaning.Api/
│   │   ├── Controllers/
│   │   │   ├── CategoriesController.cs
│   │   │   ├── ClientsController.cs
│   │   │   ├── ItemsController.cs
│   │   │   └── OrdersController.cs
│   │   ├── Extensions/
│   │   │   ├── GenerationServiceCollectionExtensions.cs
│   │   │   └── ServiceCollectionExtensions.cs
│   │   ├── Generation/
│   │   │   ├── GeneratedDataConsumer.cs
│   │   │   └── NatsConsumerOptions.cs
│   │   ├── Infrastructure/
│   │   │   └── ApiExceptionHandler.cs
│   │   ├── Properties/
│   │   │   └── launchSettings.json
│   │   ├── DryCleaning.Api.csproj
│   │   └── Program.cs
│   ├── DryCleaning.Application/
│   │   ├── Exceptions/
│   │   │   └── EntityInUseException.cs
│   │   ├── Services/
│   │   │   ├── CategoryService.cs
│   │   │   ├── ClientService.cs
│   │   │   ├── GeneratedDataValidator.cs
│   │   │   ├── ItemService.cs
│   │   │   └── OrderService.cs
│   │   └── DryCleaning.Application.csproj
│   ├── DryCleaning.Contracts/
│   │   ├── Dto/
│   │   │   ├── CategoryDto.cs
│   │   │   ├── CategoryPopularityDto.cs
│   │   │   ├── ClientDto.cs
│   │   │   ├── ClientItemsCountDto.cs
│   │   │   ├── ClientSpendingDto.cs
│   │   │   ├── ItemDto.cs
│   │   │   ├── OrderDto.cs
│   │   │   ├── UpsertCategoryDto.cs
│   │   │   ├── UpsertClientDto.cs
│   │   │   ├── UpsertItemDto.cs
│   │   │   └── UpsertOrderDto.cs
│   │   ├── Generation/
│   │   │   ├── GeneratedDataBatch.cs
│   │   │   └── GenerationProtocol.cs
│   │   ├── Interfaces/
│   │   │   ├── ICategoryService.cs
│   │   │   ├── IClientService.cs
│   │   │   ├── IGeneratedDataImporter.cs
│   │   │   ├── IItemService.cs
│   │   │   └── IOrderService.cs
│   │   └── DryCleaning.Contracts.csproj
│   ├── DryCleaning.Domain/
│   │   ├── Entities/
│   │   │   ├── Category.cs
│   │   │   ├── Client.cs
│   │   │   ├── Item.cs
│   │   │   └── Order.cs
│   │   ├── Enums/
│   │   │   ├── CleaningType.cs
│   │   │   └── OrderStatus.cs
│   │   ├── Interfaces/
│   │   │   ├── ICategoryRepository.cs
│   │   │   ├── IClientRepository.cs
│   │   │   ├── IItemRepository.cs
│   │   │   ├── IOrderRepository.cs
│   │   │   └── IRepository.cs
│   │   ├── Models/
│   │   │   └── ClientItemsCount.cs
│   │   ├── Seeds/
│   │   │   ├── DryCleaningData.cs
│   │   │   └── DryCleaningDataSeeder.cs
│   │   └── DryCleaning.Domain.csproj
│   ├── DryCleaning.Infrastructure.InMemory/
│   │   ├── InMemoryCategoryRepository.cs
│   │   ├── InMemoryClientRepository.cs
│   │   ├── InMemoryItemRepository.cs
│   │   ├── InMemoryOrderRepository.cs
│   │   ├── InMemoryRepository.cs
│   │   └── DryCleaning.Infrastructure.InMemory.csproj
│   ├── DryCleaning.Infrastructure.EfCore/
│   │   ├── Entities/
│   │   │   └── ProcessedGenerationBatch.cs
│   │   ├── Generation/
│   │   │   └── EfGeneratedDataImporter.cs
│   │   ├── Migrations/
│   │   │   ├── 20261202150540_InitialCreate.cs
│   │   │   ├── 20261202150540_InitialCreate.Designer.cs
│   │   │   ├── 20261202150622_SeedInitialData.cs
│   │   │   ├── 20261202150622_SeedInitialData.Designer.cs
│   │   │   ├── 20261203110258_ConvertReceiptDate.cs
│   │   │   ├── 20261203110258_ConvertReceiptDate.Designer.cs
│   │   │   ├── 20261213220101_TrackGeneratedBatches.cs
│   │   │   ├── 20261213220101_TrackGeneratedBatches.Designer.cs
│   │   │   └── CleaningDbContextModelSnapshot.cs
│   │   ├── CategoryConfiguration.cs
│   │   ├── ClientConfiguration.cs
│   │   ├── CleaningDbContext.cs
│   │   ├── DesignTimeDbContextFactory.cs
│   │   ├── EfCategoryRepository.cs
│   │   ├── EfClientRepository.cs
│   │   ├── EfItemRepository.cs
│   │   ├── EfOrderRepository.cs
│   │   ├── EfRepository.cs
│   │   ├── ItemConfiguration.cs
│   │   ├── OrderConfiguration.cs
│   │   ├── ProcessedGenerationBatchConfiguration.cs
│   │   ├── ServiceCollectionExtensions.cs
│   │   └── DryCleaning.Infrastructure.EfCore.csproj
│   ├── DryCleaning.ServiceDefaults/
│   │   ├── Extensions.cs
│   │   └── DryCleaning.ServiceDefaults.csproj
│   ├── DryCleaning.AppHost/
│   │   ├── Properties/
│   │   │   └── launchSettings.json
│   │   ├── AppHost.cs
│   │   ├── aspire.config.json
│   │   └── DryCleaning.AppHost.csproj
│   ├── DryCleaning.MigrationService/
│   │   ├── DryCleaning.MigrationService.csproj
│   │   └── Program.cs
│   └── DryCleaning.Generator/
│       ├── DryCleaningDataGenerator.cs
│       ├── DryCleaning.Generator.csproj
│       ├── GeneratorOptions.cs
│       ├── GeneratorWorker.cs
│       ├── NatsBatchPublisher.cs
│       └── Program.cs
└── tests/
    └── DryCleaning.Tests/
        ├── ApiTests.cs
        ├── CategoryPopularityTests.cs
        ├── CategoryServiceTests.cs
        ├── ClientServiceTests.cs
        ├── ClientsWithLongestProcessingTests.cs
        ├── DryCleaning.Tests.csproj
        ├── EfCategoryRepositoryTests.cs
        ├── EfClientRepositoryTests.cs
        ├── EfItemRepositoryTests.cs
        ├── EfOrderRepositoryTests.cs
        ├── EfSqliteSet.cs
        ├── GeneratedDataImportTests.cs
        ├── GeneratedDataTests.cs
        ├── GenerationProtocolTests.cs
        ├── InMemoryApiFactory.cs
        ├── ItemServiceTests.cs
        ├── OrderServiceTests.cs
        ├── OrdersInProcessingTests.cs
        ├── ServiceSet.cs
        ├── TopClientsByItemsInPeriodTests.cs
        ├── TopSpenderClientTests.cs
        └── xunit.runner.json
```

## Сборка и запуск тестов

Локально тесты запускаются одной командой:

```bash
dotnet test
```
