using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserOnboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "OnboardedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            // Mevcut kullanıcılar paneli zaten tanıyor: tur yalnızca bundan sonra kaydolanlara (ve henüz hiç
            // giriş yapmamış olanlara) ilk girişlerinde gösterilir.
            migrationBuilder.Sql("UPDATE Users SET OnboardedAt = LastLoginAt WHERE LastLoginAt IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OnboardedAt",
                table: "Users");
        }
    }
}
