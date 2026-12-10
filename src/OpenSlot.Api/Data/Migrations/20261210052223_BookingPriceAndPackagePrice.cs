using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BookingPriceAndPackagePrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "CustomerPackages",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "Bookings",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            // Mevcut rezervasyonlar: fiyat kaydı yoktu; hizmetin bugünkü fiyatı yazılır (en iyi tahmin).
            migrationBuilder.Sql(
                "UPDATE b SET b.[Price] = s.[Price] FROM [Bookings] b INNER JOIN [Services] s ON s.[Id] = b.[ServiceId] WHERE b.[Price] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CustomerPackage_Price",
                table: "CustomerPackages",
                sql: "[Price] IS NULL OR [Price] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CustomerPackage_Price",
                table: "CustomerPackages");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "CustomerPackages");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "Bookings");
        }
    }
}
