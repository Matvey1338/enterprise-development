using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DryCleaning.Infrastructure.EfCore.Migrations
{
    /// <summary>
    /// Первоначальное заполнение таблиц данными из DryCleaningDataSeeder:
    /// идентификаторы сдвинуты на единицу и начинаются с 1, так как значение 0
    /// в автоинкрементной колонке MySQL приводит к генерации нового значения;
    /// даты зафиксированы относительно опорной даты 2026-12-02
    /// </summary>
    public partial class SeedInitialData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "CategoryId", "CleaningPrice", "Name", "RecommendedCleaningType" },
                values: new object[,]
                {
                    { 1, 1500m, "Верхняя одежда", "Dry" },
                    { 2, 950m, "Костюмы", "Dry" },
                    { 3, 800m, "Платья", "Aqua" },
                    { 4, 350m, "Рубашки", "Aqua" },
                    { 5, 450m, "Брюки", "Dry" },
                    { 6, 2500m, "Ковры", "Wet" },
                    { 7, 3200m, "Меховые изделия", "Fur" },
                    { 8, 1900m, "Кожаные изделия", "Leather" },
                    { 9, 1200m, "Шторы", "Wet" },
                    { 10, 1000m, "Одеяла", "Wet" },
                });

            migrationBuilder.InsertData(
                table: "Clients",
                columns: new[] { "ClientId", "FullName", "Phone" },
                values: new object[,]
                {
                    { 1, "Иванов Иван Иванович", "+7 (912) 345-67-89" },
                    { 2, "Петров Пётр Петрович", "+7 (923) 456-78-90" },
                    { 3, "Сидорова Анна Сергеевна", "+7 (934) 567-89-01" },
                    { 4, "Кузнецов Алексей Владимирович", "+7 (945) 678-90-12" },
                    { 5, "Смирнова Елена Андреевна", "+7 (956) 789-01-23" },
                    { 6, "Васильев Дмитрий Николаевич", "+7 (967) 890-12-34" },
                    { 7, "Морозова Ольга Ивановна", "+7 (978) 901-23-45" },
                    { 8, "Фёдоров Сергей Павлович", "+7 (989) 012-34-56" },
                    { 9, "Новикова Мария Александровна", "+7 (990) 123-45-67" },
                    { 10, "Волков Артём Игоревич", "+7 (901) 234-56-78" },
                    { 11, "Зайцева Наталья Викторовна", "+7 (912) 345-67-80" },
                    { 12, "Соловьёв Игорь Олегович", "+7 (923) 456-78-91" },
                });

            migrationBuilder.InsertData(
                table: "Items",
                columns: new[] { "ItemId", "CategoryId", "Material", "Name" },
                values: new object[,]
                {
                    { 1, 1, "шерсть", "Пальто" },
                    { 2, 2, "полушерсть", "Пиджак" },
                    { 3, 4, "хлопок", "Рубашка" },
                    { 4, 5, "шерсть", "Брюки классические" },
                    { 5, 1, "синтепон", "Пуховик" },
                    { 6, 2, "полушерсть", "Пиджак" },
                    { 7, 6, "шерсть", "Ковёр" },
                    { 8, 1, "кашемир", "Пальто" },
                    { 9, 3, "шёлк", "Платье вечернее" },
                    { 10, 5, "деним", "Джинсы" },
                    { 11, 2, "полушерсть", "Пиджак" },
                    { 12, 4, "хлопок", "Рубашка" },
                    { 13, 1, "драп", "Пальто" },
                    { 14, 3, "вискоза", "Платье" },
                    { 15, 4, "хлопок", "Рубашка" },
                    { 16, 1, "шерсть", "Пальто" },
                    { 17, 2, "полушерсть", "Пиджак" },
                    { 18, 7, "норка", "Шуба" },
                    { 19, 8, "кожа", "Куртка кожаная" },
                    { 20, 3, "шёлк", "Платье вечернее" },
                    { 21, 1, "синтепон", "Пуховик" },
                    { 22, 2, "полушерсть", "Пиджак" },
                    { 23, 9, "лён", "Шторы" },
                    { 24, 10, "синтепон", "Одеяло" },
                    { 25, 8, "кожа", "Куртка кожаная" },
                    { 26, 6, "шерсть", "Ковёр" },
                    { 27, 1, "драп", "Пальто" },
                    { 28, 7, "норка", "Шуба" },
                });

            migrationBuilder.InsertData(
                table: "Orders",
                columns: new[] { "OrderId", "ClientId", "CompletionTermDays", "ItemId", "ReceiptDate", "Status" },
                values: new object[,]
                {
                    { 1, 1, 5, 1, new DateTime(2026, 10, 21), "Issued" },
                    { 2, 1, 4, 2, new DateTime(2026, 10, 13), "Completed" },
                    { 3, 1, 3, 3, new DateTime(2026, 9, 3), "Completed" },
                    { 4, 1, 3, 4, new DateTime(2026, 8, 24), "Issued" },
                    { 5, 2, 5, 5, new DateTime(2026, 10, 18), "Issued" },
                    { 6, 2, 4, 6, new DateTime(2026, 9, 28), "Issued" },
                    { 7, 2, 10, 7, new DateTime(2026, 10, 22), "Completed" },
                    { 8, 3, 5, 8, new DateTime(2026, 10, 8), "Completed" },
                    { 9, 3, 3, 9, new DateTime(2026, 9, 23), "Issued" },
                    { 10, 3, 3, 10, new DateTime(2026, 8, 29), "Completed" },
                    { 11, 4, 4, 11, new DateTime(2026, 10, 3), "Issued" },
                    { 12, 4, 3, 12, new DateTime(2026, 9, 18), "Issued" },
                    { 13, 5, 5, 13, new DateTime(2026, 9, 13), "Issued" },
                    { 14, 5, 3, 14, new DateTime(2026, 9, 8), "Completed" },
                    { 15, 6, 3, 15, new DateTime(2026, 8, 25), "Completed" },
                    { 16, 2, 5, 16, new DateTime(2026, 12, 1), "InProcessing" },
                    { 17, 6, 4, 17, new DateTime(2026, 11, 20), "InProcessing" },
                    { 18, 7, 14, 18, new DateTime(2026, 11, 17), "InProcessing" },
                    { 19, 12, 14, 19, new DateTime(2026, 11, 12), "InProcessing" },
                    { 20, 9, 3, 20, new DateTime(2026, 2, 5), "Issued" },
                    { 21, 1, 6, 21, new DateTime(2026, 11, 29), "Accepted" },
                    { 22, 5, 4, 22, new DateTime(2026, 11, 27), "Completed" },
                    { 23, 7, 14, 23, new DateTime(2025, 11, 17), "Issued" },
                    { 24, 11, 7, 24, new DateTime(2025, 10, 28), "Issued" },
                    { 25, 10, 6, 25, new DateTime(2025, 11, 7), "Completed" },
                    { 26, 8, 8, 26, new DateTime(2025, 10, 8), "Cancelled" },
                    { 27, 10, 5, 27, new DateTime(2025, 11, 27), "Issued" },
                    { 28, 11, 10, 28, new DateTime(2025, 10, 18), "Issued" },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Orders",
                keyColumn: "OrderId",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28 });

            migrationBuilder.DeleteData(
                table: "Items",
                keyColumn: "ItemId",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28 });

            migrationBuilder.DeleteData(
                table: "Clients",
                keyColumn: "ClientId",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });

            migrationBuilder.DeleteData(
                table: "Categories",
                keyColumn: "CategoryId",
                keyValues: new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });
        }
    }
}
