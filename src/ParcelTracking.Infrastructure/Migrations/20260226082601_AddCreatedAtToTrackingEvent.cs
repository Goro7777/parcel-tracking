using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParcelTracking.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCreatedAtToTrackingEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrackingEvents_ParcelId",
                table: "TrackingEvents");

            migrationBuilder.DropIndex(
                name: "IX_TrackingEvents_Timestamp",
                table: "TrackingEvents");

            // Add column as nullable first
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "TrackingEvents",
                type: "timestamp with time zone",
                nullable: true);

            // Backfill: CreatedAt = Timestamp + random 1-30 minutes for existing records
            migrationBuilder.Sql(@"
                UPDATE ""TrackingEvents"" 
                SET ""CreatedAt"" = ""Timestamp"" + (INTERVAL '1 minute' * (1 + FLOOR(RANDOM() * 30)::INTEGER))
                WHERE ""CreatedAt"" IS NULL");

            // Make it non-nullable
            migrationBuilder.Sql(@"
                ALTER TABLE ""TrackingEvents"" 
                ALTER COLUMN ""CreatedAt"" SET NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TrackingEvents_ParcelId_Timestamp",
                table: "TrackingEvents",
                columns: new[] { "ParcelId", "Timestamp" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TrackingEvents_ParcelId_Timestamp",
                table: "TrackingEvents");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "TrackingEvents");

            migrationBuilder.CreateIndex(
                name: "IX_TrackingEvents_ParcelId",
                table: "TrackingEvents",
                column: "ParcelId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackingEvents_Timestamp",
                table: "TrackingEvents",
                column: "Timestamp");
        }
    }
}
