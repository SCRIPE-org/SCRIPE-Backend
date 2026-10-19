using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class VenueSchemaNamingAlignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "VENUE");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "VenueProfiles",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "SchedulableResources",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                newName: "ResourceCapacityBuckets",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "Reservations",
                newName: "Reservations",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                newName: "MaintenanceBlocks",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageType",
                newName: "FacilityResourceUsageType",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "FacilityResourceProfiles",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "Facilities",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                newName: "CapacityLedgerEntries",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                newName: "BookingStatusHistories",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                newName: "BookingRequests",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                newName: "BookingIdempotencyRecords",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                newName: "BookingHolds",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                newName: "Blackouts",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                newName: "AvailabilityWindows",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                newName: "AvailabilityExceptions",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                newName: "AvailabilityCalendars",
                newSchema: "VENUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                schema: "VENUE",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                schema: "VENUE",
                newName: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                schema: "VENUE",
                newName: "ResourceCapacityBuckets");

            migrationBuilder.RenameTable(
                name: "Reservations",
                schema: "VENUE",
                newName: "Reservations");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                schema: "VENUE",
                newName: "MaintenanceBlocks");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageType",
                schema: "VENUE",
                newName: "FacilityResourceUsageType");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                schema: "VENUE",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "Facilities",
                schema: "VENUE",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                schema: "VENUE",
                newName: "CapacityLedgerEntries");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                schema: "VENUE",
                newName: "BookingStatusHistories");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                schema: "VENUE",
                newName: "BookingRequests");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                schema: "VENUE",
                newName: "BookingIdempotencyRecords");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                schema: "VENUE",
                newName: "BookingHolds");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                schema: "VENUE",
                newName: "Blackouts");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                schema: "VENUE",
                newName: "AvailabilityWindows");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                schema: "VENUE",
                newName: "AvailabilityExceptions");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                schema: "VENUE",
                newName: "AvailabilityCalendars");
        }
    }
}
