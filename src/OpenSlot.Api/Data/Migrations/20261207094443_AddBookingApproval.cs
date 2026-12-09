using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenSlot.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs");

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "Services",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                table: "Bookings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs",
                columns: new[] { "BookingId", "Kind", "Channel" },
                unique: true,
                filter: "[Kind] IN (1, 2, 3, 5)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                table: "Bookings");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationLogs_BookingId_Kind_Channel",
                table: "NotificationLogs",
                columns: new[] { "BookingId", "Kind", "Channel" },
                unique: true,
                filter: "[Kind] IN (1, 2, 3)");
        }
    }
}
