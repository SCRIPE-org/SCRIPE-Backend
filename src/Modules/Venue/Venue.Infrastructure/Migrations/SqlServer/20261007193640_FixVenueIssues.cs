using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the FixVenueIssues type.
    /// </summary>
    public partial class FixVenueIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "VenueProfiles",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "SchedulableResources",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ResourceCapacityBuckets",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Reservations",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "MaintenanceBlocks",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "FacilityResourceUsageType",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "FacilityResourceProfiles",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Facilities",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "CapacityLedgerEntries",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BookingStatusHistories",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BookingRequests",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BookingIdempotencyRecords",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "BookingHolds",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Blackouts",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "AvailabilityWindows",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "AvailabilityExceptions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "AvailabilityCalendars",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "MaintenanceBlocks");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "FacilityResourceUsageType");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Facilities");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BookingRequests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "BookingHolds");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Blackouts");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "AvailabilityWindows");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "AvailabilityExceptions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "AvailabilityCalendars");
        }
    }
}
