using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParcelTracking.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateTrackingEventIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrackingEvents_EventType",
                table: "TrackingEvents");

            migrationBuilder.CreateIndex(
                name: "IX_TrackingEvents_EventType_Timestamp",
                table: "TrackingEvents",
                columns: new[] { "EventType", "Timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrackingEvents_EventType_Timestamp",
                table: "TrackingEvents");

            migrationBuilder.CreateIndex(
                name: "IX_TrackingEvents_EventType",
                table: "TrackingEvents",
                column: "EventType");
        }
    }
}
