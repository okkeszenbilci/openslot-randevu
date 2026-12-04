using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeOffsAndBookingPolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CancelNoticeMinutes",
                table: "Services",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxAdvanceDays",
                table: "Services",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinNoticeMinutes",
                table: "Services",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TimeOffs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    ResourceId = table.Column<int>(type: "int", nullable: true),
                    Start = table.Column<DateTime>(type: "datetime2", nullable: false),
                    End = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TimeOffs", x => x.Id);
                    table.CheckConstraint("CK_TimeOff_Range", "[End] > [Start]");
                    table.ForeignKey(
                        name: "FK_TimeOffs_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TimeOffs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Service_CancelNotice",
                table: "Services",
                sql: "[CancelNoticeMinutes] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Service_MaxAdvance",
                table: "Services",
                sql: "[MaxAdvanceDays] IS NULL OR [MaxAdvanceDays] >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Service_MinNotice",
                table: "Services",
                sql: "[MinNoticeMinutes] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_TimeOffs_ResourceId",
                table: "TimeOffs",
                column: "ResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeOffs_TenantId_Start",
                table: "TimeOffs",
                columns: new[] { "TenantId", "Start" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TimeOffs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Service_CancelNotice",
                table: "Services");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Service_MaxAdvance",
                table: "Services");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Service_MinNotice",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "CancelNoticeMinutes",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "MaxAdvanceDays",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "MinNoticeMinutes",
                table: "Services");
        }
    }
}
