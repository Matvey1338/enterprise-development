using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DryCleaning.Infrastructure.EfCore.Migrations
{
    /// <summary>
    /// Конвертер значений для даты приёма заказа: колонка date читается
    /// провайдером MySql.EntityFrameworkCore как DateTime и преобразуется
    /// в DateOnly; схема таблиц не меняется, миграция фиксирует изменение модели
    /// </summary>
    public partial class ConvertReceiptDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
