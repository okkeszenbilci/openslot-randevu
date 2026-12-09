using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWebhookSecret : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Secret",
                table: "Webhooks",
                type: "varchar(100)",
                unicode: false,
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // Mevcut webhook'lara her biri için ayrı rastgele imza anahtarı (whsec_ + 64 hex). NEWID() satır başına
            // yeniden hesaplanır (CRYPT_GEN_RANDOM/RAND'ın sorgu başına bir kez hesaplanma riski yok).
            migrationBuilder.Sql(
                "UPDATE Webhooks SET Secret = 'whsec_' + LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', CONVERT(varchar(36), NEWID()) + CONVERT(varchar(36), NEWID())), 2)) WHERE Secret = ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Secret",
                table: "Webhooks");
        }
    }
}
