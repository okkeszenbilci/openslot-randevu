using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConsentsAndBookingCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowResourceChoice",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyNotice",
                table: "Tenants",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PrivacyNoticeVersion",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Bookings",
                type: "varchar(12)",
                unicode: false,
                maxLength: 12,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "Consents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    TextVersion = table.Column<int>(type: "int", nullable: false),
                    GivenAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Consents_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Consents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tenant_NoticeVersion",
                table: "Tenants",
                sql: "[PrivacyNoticeVersion] >= 1");

            // Mevcut rezervasyonlara benzersiz kod ver (benzersiz index'ten önce). Yeni kodlar uygulamada
            // BookingCode.New() ile üretilir; burada NEWID'den türetilen 8 onaltılık karakter yeterli.
            migrationBuilder.Sql(
                "UPDATE [Bookings] SET [Code] = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 8) WHERE [Code] = '';");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_TenantId_Code",
                table: "Bookings",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Consents_BookingId",
                table: "Consents",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Consents_TenantId",
                table: "Consents",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Consents");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tenant_NoticeVersion",
                table: "Tenants");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_TenantId_Code",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "AllowResourceChoice",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PrivacyNotice",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PrivacyNoticeVersion",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Bookings");
        }
    }
}
