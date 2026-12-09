using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWaitlist : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "BookingId",
                table: "NotificationLogs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "WaitlistEntryId",
                table: "NotificationLogs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WaitlistEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CustomerPhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PhoneKey = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    CustomerEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ConsentVersion = table.Column<int>(type: "int", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NotifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaitlistEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WaitlistEntries_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WaitlistEntries_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_WaitlistEntryId",
                table: "NotificationLogs",
                column: "WaitlistEntryId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationLog_Target",
                table: "NotificationLogs",
                sql: "([BookingId] IS NOT NULL AND [WaitlistEntryId] IS NULL) OR ([BookingId] IS NULL AND [WaitlistEntryId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_ServiceId",
                table: "WaitlistEntries",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_Status_Date",
                table: "WaitlistEntries",
                columns: new[] { "Status", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_TenantId_ServiceId_Date_PhoneKey",
                table: "WaitlistEntries",
                columns: new[] { "TenantId", "ServiceId", "Date", "PhoneKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_NotificationLogs_WaitlistEntries_WaitlistEntryId",
                table: "NotificationLogs",
                column: "WaitlistEntryId",
                principalTable: "WaitlistEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_NotificationLogs_WaitlistEntries_WaitlistEntryId",
                table: "NotificationLogs");

            migrationBuilder.DropTable(
                name: "WaitlistEntries");

            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_WaitlistEntryId",
                table: "NotificationLogs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationLog_Target",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "WaitlistEntryId",
                table: "NotificationLogs");

            migrationBuilder.AlterColumn<int>(
                name: "BookingId",
                table: "NotificationLogs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
