using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSignupPhoneAndDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Users",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedDomain",
                table: "Tenants",
                type: "varchar(253)",
                unicode: false,
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "RequestedDomainStatus",
                table: "Tenants",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerPhone",
                table: "SignupRequests",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedDomain",
                table: "SignupRequests",
                type: "varchar(253)",
                unicode: false,
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "RequestedDomainStatus",
                table: "SignupRequests",
                type: "tinyint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RequestedDomain",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "RequestedDomainStatus",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "OwnerPhone",
                table: "SignupRequests");

            migrationBuilder.DropColumn(
                name: "RequestedDomain",
                table: "SignupRequests");

            migrationBuilder.DropColumn(
                name: "RequestedDomainStatus",
                table: "SignupRequests");
        }
    }
}
