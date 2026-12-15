using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSitePlanRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RequestedSitePlan",
                table: "Tenants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SitePlanRequestedAt",
                table: "Tenants",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequestedSitePlan",
                table: "SignupRequests",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestedSitePlan",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "SitePlanRequestedAt",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "RequestedSitePlan",
                table: "SignupRequests");
        }
    }
}
