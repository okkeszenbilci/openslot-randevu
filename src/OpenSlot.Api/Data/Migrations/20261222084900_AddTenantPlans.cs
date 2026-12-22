using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FreeLimitNoticeMonth",
                table: "Tenants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Plan",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PlanNoticesSent",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PlanUntil",
                table: "Tenants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TenantPlan",
                table: "SitePayments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Paketlerden önce kayıtlı işletmeler 1 yıl boyunca bugünkü koşullarla (Legacy = 3) devam eder.
            // Süre migration'ın çalıştığı günden (Türkiye saatiyle) sayılır; bitince de kendiliğinden kapanmaz.
            migrationBuilder.Sql("EXEC(N'UPDATE Tenants SET [Plan] = 3, PlanUntil = CAST(DATEADD(YEAR, 1, DATEADD(HOUR, 3, SYSUTCDATETIME())) AS date)')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FreeLimitNoticeMonth",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PlanNoticesSent",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PlanUntil",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "TenantPlan",
                table: "SitePayments");
        }
    }
}
