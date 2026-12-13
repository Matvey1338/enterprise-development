using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DryCleaning.Infrastructure.EfCore.Migrations
{
    /// <summary>
    /// Таблица квитанций обработки пакетов сгенерированных данных: первичный ключ - идентификатор
    /// пакета, поэтому повторная вставка той же квитанции невозможна и повторная доставка
    /// сообщения пропускается
    /// </summary>
    public partial class TrackGeneratedBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProcessedGenerationBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedGenerationBatches", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProcessedGenerationBatches");
        }
    }
}
