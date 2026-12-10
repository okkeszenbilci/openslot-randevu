using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWaitlistHoldsAndCalendarSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TimeOffs_ResourceId",
                table: "TimeOffs");

            migrationBuilder.AddColumn<DateTime>(
                name: "HoldEnd",
                table: "WaitlistEntries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HoldResources",
                table: "WaitlistEntries",
                type: "varchar(200)",
                unicode: false,
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HoldStart",
                table: "WaitlistEntries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HoldToken",
                table: "WaitlistEntries",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HoldUntil",
                table: "WaitlistEntries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsExternal",
                table: "TimeOffs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ExternalCalendarError",
                table: "Resources",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalCalendarSyncedAt",
                table: "Resources",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalCalendarUrl",
                table: "Resources",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_HoldToken",
                table: "WaitlistEntries",
                column: "HoldToken",
                unique: true,
                filter: "[HoldToken] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WaitlistEntries_TenantId_Status_HoldUntil",
                table: "WaitlistEntries",
                columns: new[] { "TenantId", "Status", "HoldUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_TimeOffs_ResourceId_IsExternal",
                table: "TimeOffs",
                columns: new[] { "ResourceId", "IsExternal" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WaitlistEntries_HoldToken",
                table: "WaitlistEntries");

            migrationBuilder.DropIndex(
                name: "IX_WaitlistEntries_TenantId_Status_HoldUntil",
                table: "WaitlistEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeOffs_ResourceId_IsExternal",
                table: "TimeOffs");

            migrationBuilder.DropColumn(
                name: "HoldEnd",
                table: "WaitlistEntries");

            migrationBuilder.DropColumn(
                name: "HoldResources",
                table: "WaitlistEntries");

            migrationBuilder.DropColumn(
                name: "HoldStart",
                table: "WaitlistEntries");

            migrationBuilder.DropColumn(
                name: "HoldToken",
                table: "WaitlistEntries");

            migrationBuilder.DropColumn(
                name: "HoldUntil",
                table: "WaitlistEntries");

            migrationBuilder.DropColumn(
                name: "IsExternal",
                table: "TimeOffs");

            migrationBuilder.DropColumn(
                name: "ExternalCalendarError",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "ExternalCalendarSyncedAt",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "ExternalCalendarUrl",
                table: "Resources");

            migrationBuilder.CreateIndex(
                name: "IX_TimeOffs_ResourceId",
                table: "TimeOffs",
                column: "ResourceId");
        }
    }
}
