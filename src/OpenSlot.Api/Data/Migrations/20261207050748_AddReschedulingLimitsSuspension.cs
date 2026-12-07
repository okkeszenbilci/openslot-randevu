using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReschedulingLimitsSuspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs");

            migrationBuilder.AddColumn<int>(
                name: "MaxBookingsPerPhonePerDay",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedAt",
                table: "Tenants",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspensionReason",
                table: "Tenants",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenant_MaxBookingsPerPhone",
                table: "Tenants",
                sql: "[MaxBookingsPerPhonePerDay] BETWEEN 0 AND 50");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs",
                columns: new[] { "BookingId", "Kind", "Channel" },
                unique: true,
                filter: "[Kind] IN (1, 2, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenant_MaxBookingsPerPhone",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "MaxBookingsPerPhonePerDay",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "SuspensionReason",
                table: "Tenants");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs",
                columns: new[] { "BookingId", "Kind", "Channel" },
                unique: true);
        }
    }
}
