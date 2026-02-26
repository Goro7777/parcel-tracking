using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParcelTracking.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCreatedAtToDeliveryConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add column as nullable first
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                table: "DeliveryConfirmations",
                type: "timestamp with time zone",
                nullable: true);

            // Backfill: CreatedAt = DeliveredAt + random 1-30 minutes for existing records
            migrationBuilder.Sql(@"
                UPDATE ""DeliveryConfirmations"" 
                SET ""CreatedAt"" = ""DeliveredAt"" + (INTERVAL '1 minute' * (1 + FLOOR(RANDOM() * 30)::INTEGER))
                WHERE ""CreatedAt"" IS NULL");

            // Make it non-nullable
            migrationBuilder.Sql(@"
                ALTER TABLE ""DeliveryConfirmations"" 
                ALTER COLUMN ""CreatedAt"" SET NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "DeliveryConfirmations");
        }
    }
}
