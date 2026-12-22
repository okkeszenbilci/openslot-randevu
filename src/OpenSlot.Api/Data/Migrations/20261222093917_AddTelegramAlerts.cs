using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTelegramAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TelegramMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Text = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TelegramSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    ProtectedToken = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    BotName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChatId = table.Column<long>(type: "bigint", nullable: true),
                    ChatName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OnSignup = table.Column<bool>(type: "bit", nullable: false),
                    OnSupport = table.Column<bool>(type: "bit", nullable: false),
                    OnPlanRequest = table.Column<bool>(type: "bit", nullable: false),
                    LastSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramSettings", x => x.Id);
                    table.CheckConstraint("CK_TelegramSettings_Single", "[Id] = 1");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramMessages_NextAttemptAt",
                table: "TelegramMessages",
                column: "NextAttemptAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TelegramMessages");

            migrationBuilder.DropTable(
                name: "TelegramSettings");
        }
    }
}
