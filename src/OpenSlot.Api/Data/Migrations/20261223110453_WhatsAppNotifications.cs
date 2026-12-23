using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "WhatsAppEnabled",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "NotificationLogs",
                type: "varchar(300)",
                unicode: false,
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TemplateValues",
                table: "NotificationLogs",
                type: "nvarchar(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WhatsAppConsentAt",
                table: "Bookings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WhatsAppContacts",
                columns: table => new
                {
                    Phone = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    OptedOutAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastReplyAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppContacts", x => x.Phone);
                });

            migrationBuilder.CreateTable(
                name: "WhatsAppSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    PhoneNumberId = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    BusinessAccountId = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    ProtectedToken = table.Column<string>(type: "varchar(4000)", unicode: false, maxLength: 4000, nullable: false),
                    ProtectedAppSecret = table.Column<string>(type: "varchar(2000)", unicode: false, maxLength: 2000, nullable: false),
                    VerifyToken = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    DisplayPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VerifiedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PhoneStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    WebhookVerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppSettings", x => x.Id);
                    table.CheckConstraint("CK_WhatsAppSettings_Single", "[Id] = 1");
                });

            migrationBuilder.CreateTable(
                name: "WhatsAppTemplates",
                columns: table => new
                {
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppTemplates", x => x.Kind);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_ExternalId",
                table: "NotificationLogs",
                column: "ExternalId",
                filter: "[ExternalId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WhatsAppContacts");

            migrationBuilder.DropTable(
                name: "WhatsAppSettings");

            migrationBuilder.DropTable(
                name: "WhatsAppTemplates");

            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_ExternalId",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "WhatsAppEnabled",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "TemplateValues",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "WhatsAppConsentAt",
                table: "Bookings");
        }
    }
}
