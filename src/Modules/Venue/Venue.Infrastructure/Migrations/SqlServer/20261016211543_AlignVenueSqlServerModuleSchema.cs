using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AlignVenueSqlServerModuleSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "venue");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "VenueProfiles",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "SchedulableResources",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                newName: "ResourceCapacityBuckets",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "Reservations",
                newName: "Reservations",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                newName: "MaintenanceBlocks",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageType",
                newName: "FacilityResourceUsageType",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "FacilityResourceProfiles",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "Facilities",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                newName: "CapacityLedgerEntries",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                newName: "BookingStatusHistories",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                newName: "BookingRequests",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                newName: "BookingIdempotencyRecords",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                newName: "BookingHolds",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                newName: "Blackouts",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                newName: "AvailabilityWindows",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                newName: "AvailabilityExceptions",
                newSchema: "venue");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                newName: "AvailabilityCalendars",
                newSchema: "venue");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                schema: "venue",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                schema: "venue",
                newName: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                schema: "venue",
                newName: "ResourceCapacityBuckets");

            migrationBuilder.RenameTable(
                name: "Reservations",
                schema: "venue",
                newName: "Reservations");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                schema: "venue",
                newName: "MaintenanceBlocks");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageType",
                schema: "venue",
                newName: "FacilityResourceUsageType");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                schema: "venue",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "Facilities",
                schema: "venue",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                schema: "venue",
                newName: "CapacityLedgerEntries");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                schema: "venue",
                newName: "BookingStatusHistories");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                schema: "venue",
                newName: "BookingRequests");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                schema: "venue",
                newName: "BookingIdempotencyRecords");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                schema: "venue",
                newName: "BookingHolds");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                schema: "venue",
                newName: "Blackouts");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                schema: "venue",
                newName: "AvailabilityWindows");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                schema: "venue",
                newName: "AvailabilityExceptions");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                schema: "venue",
                newName: "AvailabilityCalendars");
        }
    }
}
