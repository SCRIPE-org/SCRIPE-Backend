using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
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
            migrationBuilder.DropForeignKey(
                name: "FK_availability_calendars_schedulable_resources_resource_id",
                table: "availability_calendars");

            migrationBuilder.DropForeignKey(
                name: "FK_availability_exceptions_schedulable_resources_resource_id",
                table: "availability_exceptions");

            migrationBuilder.DropForeignKey(
                name: "FK_availability_windows_availability_calendars_availability_ca~",
                table: "availability_windows");

            migrationBuilder.DropForeignKey(
                name: "FK_availability_windows_schedulable_resources_resource_id",
                table: "availability_windows");

            migrationBuilder.DropForeignKey(
                name: "FK_blackouts_schedulable_resources_resource_id",
                table: "blackouts");

            migrationBuilder.DropForeignKey(
                name: "FK_booking_holds_booking_requests_booking_request_id",
                table: "booking_holds");

            migrationBuilder.DropForeignKey(
                name: "FK_booking_holds_reservations_reservation_id",
                table: "booking_holds");

            migrationBuilder.DropForeignKey(
                name: "FK_booking_requests_reservations_reservation_id",
                table: "booking_requests");

            migrationBuilder.DropForeignKey(
                name: "FK_booking_status_histories_reservations_reservation_id",
                table: "booking_status_histories");

            migrationBuilder.DropForeignKey(
                name: "FK_capacity_ledger_entries_booking_holds_booking_hold_id",
                table: "capacity_ledger_entries");

            migrationBuilder.DropForeignKey(
                name: "FK_capacity_ledger_entries_reservations_reservation_id",
                table: "capacity_ledger_entries");

            migrationBuilder.DropForeignKey(
                name: "FK_capacity_ledger_entries_schedulable_resources_resource_id",
                table: "capacity_ledger_entries");

            migrationBuilder.DropForeignKey(
                name: "FK_facilities_venue_profiles_venue_profile_id",
                table: "facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_facility_resource_profiles_facilities_facility_id",
                table: "facility_resource_profiles");

            migrationBuilder.DropForeignKey(
                name: "FK_maintenance_blocks_schedulable_resources_resource_id",
                table: "maintenance_blocks");

            migrationBuilder.DropForeignKey(
                name: "FK_reservations_schedulable_resources_resource_id",
                table: "reservations");

            migrationBuilder.DropForeignKey(
                name: "FK_resource_capacity_buckets_schedulable_resources_resource_id",
                table: "resource_capacity_buckets");

            migrationBuilder.DropForeignKey(
                name: "FK_schedulable_resources_schedulable_resources_parent_schedula~",
                table: "schedulable_resources");

            migrationBuilder.DropTable(
                name: "facility_resource_usage_type");

            migrationBuilder.DropPrimaryKey(
                name: "PK_reservations",
                table: "reservations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_facilities",
                table: "facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_blackouts",
                table: "blackouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_venue_profiles",
                table: "venue_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_schedulable_resources",
                table: "schedulable_resources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_resource_capacity_buckets",
                table: "resource_capacity_buckets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_maintenance_blocks",
                table: "maintenance_blocks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_facility_resource_profiles",
                table: "facility_resource_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_capacity_ledger_entries",
                table: "capacity_ledger_entries");

            migrationBuilder.DropPrimaryKey(
                name: "PK_booking_status_histories",
                table: "booking_status_histories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_booking_requests",
                table: "booking_requests");

            migrationBuilder.DropPrimaryKey(
                name: "PK_booking_idempotency_records",
                table: "booking_idempotency_records");

            migrationBuilder.DropPrimaryKey(
                name: "PK_booking_holds",
                table: "booking_holds");

            migrationBuilder.DropPrimaryKey(
                name: "PK_availability_windows",
                table: "availability_windows");

            migrationBuilder.DropPrimaryKey(
                name: "PK_availability_exceptions",
                table: "availability_exceptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_availability_calendars",
                table: "availability_calendars");

            migrationBuilder.RenameTable(
                name: "reservations",
                newName: "Reservations");

            migrationBuilder.RenameTable(
                name: "facilities",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "blackouts",
                newName: "Blackouts");

            migrationBuilder.RenameTable(
                name: "venue_profiles",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "schedulable_resources",
                newName: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "resource_capacity_buckets",
                newName: "ResourceCapacityBuckets");

            migrationBuilder.RenameTable(
                name: "maintenance_blocks",
                newName: "MaintenanceBlocks");

            migrationBuilder.RenameTable(
                name: "facility_resource_profiles",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "capacity_ledger_entries",
                newName: "CapacityLedgerEntries");

            migrationBuilder.RenameTable(
                name: "booking_status_histories",
                newName: "BookingStatusHistories");

            migrationBuilder.RenameTable(
                name: "booking_requests",
                newName: "BookingRequests");

            migrationBuilder.RenameTable(
                name: "booking_idempotency_records",
                newName: "BookingIdempotencyRecords");

            migrationBuilder.RenameTable(
                name: "booking_holds",
                newName: "BookingHolds");

            migrationBuilder.RenameTable(
                name: "availability_windows",
                newName: "AvailabilityWindows");

            migrationBuilder.RenameTable(
                name: "availability_exceptions",
                newName: "AvailabilityExceptions");

            migrationBuilder.RenameTable(
                name: "availability_calendars",
                newName: "AvailabilityCalendars");

            migrationBuilder.RenameIndex(
                name: "IX_reservations_tenant_id_status",
                table: "Reservations",
                newName: "IX_Reservations_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_reservations_tenant_id_reservation_number",
                table: "Reservations",
                newName: "IX_Reservations_tenant_id_reservation_number");

            migrationBuilder.RenameIndex(
                name: "IX_reservations_tenant_id",
                table: "Reservations",
                newName: "IX_Reservations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_reservations_resource_id_status_requested_start_utc_request~",
                table: "Reservations",
                newName: "IX_Reservations_resource_id_status_requested_start_utc_request~");

            migrationBuilder.RenameIndex(
                name: "IX_reservations_customer_party_id",
                table: "Reservations",
                newName: "IX_Reservations_customer_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_facilities_venue_profile_id_code",
                table: "Facilities",
                newName: "IX_Facilities_venue_profile_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_facilities_tenant_id",
                table: "Facilities",
                newName: "IX_Facilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_blackouts_tenant_id_resource_id_start_utc_end_utc",
                table: "Blackouts",
                newName: "IX_Blackouts_tenant_id_resource_id_start_utc_end_utc");

            migrationBuilder.RenameIndex(
                name: "IX_blackouts_tenant_id",
                table: "Blackouts",
                newName: "IX_Blackouts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_blackouts_resource_id",
                table: "Blackouts",
                newName: "IX_Blackouts_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_tenant_id_name",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_tenant_id_name");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_tenant_id_code",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_tenant_id",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_site_id",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_site_id");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_tenant_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_parent_schedulable_resource_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_parent_schedulable_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_schedulable_resources_facility_resource_profile_id",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_facility_resource_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_resource_capacity_buckets_tenant_id_resource_id_bucket_star~",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_tenant_id_resource_id_bucket_start_~");

            migrationBuilder.RenameIndex(
                name: "IX_resource_capacity_buckets_tenant_id",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_resource_capacity_buckets_resource_id",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_maintenance_blocks_tenant_id_resource_id_start_utc_end_utc",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_tenant_id_resource_id_start_utc_end_utc");

            migrationBuilder.RenameIndex(
                name: "IX_maintenance_blocks_tenant_id",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_maintenance_blocks_resource_id",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_facility_resource_profiles_tenant_id",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_facility_resource_profiles_facility_id_code",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_facility_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_capacity_ledger_entries_tenant_id",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_capacity_ledger_entries_resource_id_bucket_start_utc_create~",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_resource_id_bucket_start_utc_created_~");

            migrationBuilder.RenameIndex(
                name: "IX_capacity_ledger_entries_reservation_id",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_capacity_ledger_entries_booking_hold_id",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_booking_hold_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_status_histories_tenant_id",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_status_histories_reservation_id_created_at",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_reservation_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_booking_requests_tenant_id",
                table: "BookingRequests",
                newName: "IX_BookingRequests_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_requests_reservation_id",
                table: "BookingRequests",
                newName: "IX_BookingRequests_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_idempotency_records_tenant_id_operation_name_key",
                table: "BookingIdempotencyRecords",
                newName: "IX_BookingIdempotencyRecords_tenant_id_operation_name_key");

            migrationBuilder.RenameIndex(
                name: "IX_booking_idempotency_records_tenant_id",
                table: "BookingIdempotencyRecords",
                newName: "IX_BookingIdempotencyRecords_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_holds_tenant_id_idempotency_key",
                table: "BookingHolds",
                newName: "IX_BookingHolds_tenant_id_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_booking_holds_tenant_id",
                table: "BookingHolds",
                newName: "IX_BookingHolds_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_holds_reservation_id",
                table: "BookingHolds",
                newName: "IX_BookingHolds_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_booking_holds_expires_at_utc_status",
                table: "BookingHolds",
                newName: "IX_BookingHolds_expires_at_utc_status");

            migrationBuilder.RenameIndex(
                name: "IX_booking_holds_booking_request_id",
                table: "BookingHolds",
                newName: "IX_BookingHolds_booking_request_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_windows_tenant_id",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_windows_resource_id",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_windows_availability_calendar_id",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_availability_calendar_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_exceptions_tenant_id_resource_id_start_utc_end~",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_tenant_id_resource_id_start_utc_end_~");

            migrationBuilder.RenameIndex(
                name: "IX_availability_exceptions_tenant_id",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_exceptions_resource_id",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_calendars_tenant_id",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_availability_calendars_resource_id_effective_from_effective~",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_resource_id_effective_from_effective_~");

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "Reservations",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "Facilities",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "Blackouts",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "VenueProfiles",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "SchedulableResources",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "ResourceCapacityBuckets",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "MaintenanceBlocks",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "FacilityResourceProfiles",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "CapacityLedgerEntries",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "BookingStatusHistories",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "BookingRequests",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "BookingIdempotencyRecords",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "BookingHolds",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "AvailabilityWindows",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "AvailabilityExceptions",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "AvailabilityCalendars",
                type: "bytea",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Reservations",
                table: "Reservations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Blackouts",
                table: "Blackouts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ResourceCapacityBuckets",
                table: "ResourceCapacityBuckets",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MaintenanceBlocks",
                table: "MaintenanceBlocks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CapacityLedgerEntries",
                table: "CapacityLedgerEntries",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingStatusHistories",
                table: "BookingStatusHistories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingRequests",
                table: "BookingRequests",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingIdempotencyRecords",
                table: "BookingIdempotencyRecords",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingHolds",
                table: "BookingHolds",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityWindows",
                table: "AvailabilityWindows",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityExceptions",
                table: "AvailabilityExceptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityCalendars",
                table: "AvailabilityCalendars",
                column: "id");

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageType",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageType", x => x.id);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_facility~",
                        column: x => x.facility_resource_profile_id,
                        principalTable: "FacilityResourceProfiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageType_facility_resource_profile_id_code",
                table: "FacilityResourceUsageType",
                columns: new[] { "facility_resource_profile_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_resource_id",
                table: "AvailabilityCalendars",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_resource_id",
                table: "AvailabilityExceptions",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_availability_cale~",
                table: "AvailabilityWindows",
                column: "availability_calendar_id",
                principalTable: "AvailabilityCalendars",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_resource_id",
                table: "AvailabilityWindows",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Blackouts_SchedulableResources_resource_id",
                table: "Blackouts",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_BookingRequests_booking_request_id",
                table: "BookingHolds",
                column: "booking_request_id",
                principalTable: "BookingRequests",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_Reservations_reservation_id",
                table: "BookingHolds",
                column: "reservation_id",
                principalTable: "Reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingRequests_Reservations_reservation_id",
                table: "BookingRequests",
                column: "reservation_id",
                principalTable: "Reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingStatusHistories_Reservations_reservation_id",
                table: "BookingStatusHistories",
                column: "reservation_id",
                principalTable: "Reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_booking_hold_id",
                table: "CapacityLedgerEntries",
                column: "booking_hold_id",
                principalTable: "BookingHolds",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_reservation_id",
                table: "CapacityLedgerEntries",
                column: "reservation_id",
                principalTable: "Reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_resource_id",
                table: "CapacityLedgerEntries",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Facilities_VenueProfiles_venue_profile_id",
                table: "Facilities",
                column: "venue_profile_id",
                principalTable: "VenueProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_facility_id",
                table: "FacilityResourceProfiles",
                column: "facility_id",
                principalTable: "Facilities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_resource_id",
                table: "MaintenanceBlocks",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Reservations_SchedulableResources_resource_id",
                table: "Reservations",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_resource_id",
                table: "ResourceCapacityBuckets",
                column: "resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_parent_schedulabl~",
                table: "SchedulableResources",
                column: "parent_schedulable_resource_id",
                principalTable: "SchedulableResources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_resource_id",
                table: "AvailabilityCalendars");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_resource_id",
                table: "AvailabilityExceptions");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_availability_cale~",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_resource_id",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_Blackouts_SchedulableResources_resource_id",
                table: "Blackouts");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_BookingRequests_booking_request_id",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_Reservations_reservation_id",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingRequests_Reservations_reservation_id",
                table: "BookingRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingStatusHistories_Reservations_reservation_id",
                table: "BookingStatusHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_booking_hold_id",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_reservation_id",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_resource_id",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Facilities_VenueProfiles_venue_profile_id",
                table: "Facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_facility_id",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_resource_id",
                table: "MaintenanceBlocks");

            migrationBuilder.DropForeignKey(
                name: "FK_Reservations_SchedulableResources_resource_id",
                table: "Reservations");

            migrationBuilder.DropForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_resource_id",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_parent_schedulabl~",
                table: "SchedulableResources");

            migrationBuilder.DropTable(
                name: "FacilityResourceUsageType");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Reservations",
                table: "Reservations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Blackouts",
                table: "Blackouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ResourceCapacityBuckets",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MaintenanceBlocks",
                table: "MaintenanceBlocks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CapacityLedgerEntries",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingStatusHistories",
                table: "BookingStatusHistories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingRequests",
                table: "BookingRequests");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingIdempotencyRecords",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingHolds",
                table: "BookingHolds");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityWindows",
                table: "AvailabilityWindows");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityExceptions",
                table: "AvailabilityExceptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityCalendars",
                table: "AvailabilityCalendars");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "Facilities");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "Blackouts");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "MaintenanceBlocks");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "BookingRequests");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "BookingHolds");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "AvailabilityWindows");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "AvailabilityExceptions");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "AvailabilityCalendars");

            migrationBuilder.RenameTable(
                name: "Reservations",
                newName: "reservations");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "facilities");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                newName: "blackouts");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "venue_profiles");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "schedulable_resources");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                newName: "resource_capacity_buckets");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                newName: "maintenance_blocks");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "facility_resource_profiles");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                newName: "capacity_ledger_entries");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                newName: "booking_status_histories");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                newName: "booking_requests");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                newName: "booking_idempotency_records");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                newName: "booking_holds");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                newName: "availability_windows");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                newName: "availability_exceptions");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                newName: "availability_calendars");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_tenant_id_status",
                table: "reservations",
                newName: "IX_reservations_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_tenant_id_reservation_number",
                table: "reservations",
                newName: "IX_reservations_tenant_id_reservation_number");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_tenant_id",
                table: "reservations",
                newName: "IX_reservations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_resource_id_status_requested_start_utc_request~",
                table: "reservations",
                newName: "IX_reservations_resource_id_status_requested_start_utc_request~");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_customer_party_id",
                table: "reservations",
                newName: "IX_reservations_customer_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_venue_profile_id_code",
                table: "facilities",
                newName: "IX_facilities_venue_profile_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_tenant_id",
                table: "facilities",
                newName: "IX_facilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_tenant_id_resource_id_start_utc_end_utc",
                table: "blackouts",
                newName: "IX_blackouts_tenant_id_resource_id_start_utc_end_utc");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_tenant_id",
                table: "blackouts",
                newName: "IX_blackouts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_resource_id",
                table: "blackouts",
                newName: "IX_blackouts_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_tenant_id_name",
                table: "venue_profiles",
                newName: "IX_venue_profiles_tenant_id_name");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_tenant_id_code",
                table: "venue_profiles",
                newName: "IX_venue_profiles_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_tenant_id",
                table: "venue_profiles",
                newName: "IX_venue_profiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_site_id",
                table: "venue_profiles",
                newName: "IX_venue_profiles_site_id");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_tenant_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_parent_schedulable_resource_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_parent_schedulable_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_facility_resource_profile_id",
                table: "schedulable_resources",
                newName: "IX_schedulable_resources_facility_resource_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_tenant_id_resource_id_bucket_start_~",
                table: "resource_capacity_buckets",
                newName: "IX_resource_capacity_buckets_tenant_id_resource_id_bucket_star~");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_tenant_id",
                table: "resource_capacity_buckets",
                newName: "IX_resource_capacity_buckets_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_resource_id",
                table: "resource_capacity_buckets",
                newName: "IX_resource_capacity_buckets_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_tenant_id_resource_id_start_utc_end_utc",
                table: "maintenance_blocks",
                newName: "IX_maintenance_blocks_tenant_id_resource_id_start_utc_end_utc");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_tenant_id",
                table: "maintenance_blocks",
                newName: "IX_maintenance_blocks_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_resource_id",
                table: "maintenance_blocks",
                newName: "IX_maintenance_blocks_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_tenant_id",
                table: "facility_resource_profiles",
                newName: "IX_facility_resource_profiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_facility_id_code",
                table: "facility_resource_profiles",
                newName: "IX_facility_resource_profiles_facility_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_tenant_id",
                table: "capacity_ledger_entries",
                newName: "IX_capacity_ledger_entries_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_resource_id_bucket_start_utc_created_~",
                table: "capacity_ledger_entries",
                newName: "IX_capacity_ledger_entries_resource_id_bucket_start_utc_create~");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_reservation_id",
                table: "capacity_ledger_entries",
                newName: "IX_capacity_ledger_entries_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_booking_hold_id",
                table: "capacity_ledger_entries",
                newName: "IX_capacity_ledger_entries_booking_hold_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_tenant_id",
                table: "booking_status_histories",
                newName: "IX_booking_status_histories_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_reservation_id_created_at",
                table: "booking_status_histories",
                newName: "IX_booking_status_histories_reservation_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_tenant_id",
                table: "booking_requests",
                newName: "IX_booking_requests_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_reservation_id",
                table: "booking_requests",
                newName: "IX_booking_requests_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingIdempotencyRecords_tenant_id_operation_name_key",
                table: "booking_idempotency_records",
                newName: "IX_booking_idempotency_records_tenant_id_operation_name_key");

            migrationBuilder.RenameIndex(
                name: "IX_BookingIdempotencyRecords_tenant_id",
                table: "booking_idempotency_records",
                newName: "IX_booking_idempotency_records_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_tenant_id_idempotency_key",
                table: "booking_holds",
                newName: "IX_booking_holds_tenant_id_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_tenant_id",
                table: "booking_holds",
                newName: "IX_booking_holds_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_reservation_id",
                table: "booking_holds",
                newName: "IX_booking_holds_reservation_id");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_expires_at_utc_status",
                table: "booking_holds",
                newName: "IX_booking_holds_expires_at_utc_status");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_booking_request_id",
                table: "booking_holds",
                newName: "IX_booking_holds_booking_request_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_tenant_id",
                table: "availability_windows",
                newName: "IX_availability_windows_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_resource_id",
                table: "availability_windows",
                newName: "IX_availability_windows_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_availability_calendar_id",
                table: "availability_windows",
                newName: "IX_availability_windows_availability_calendar_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_tenant_id_resource_id_start_utc_end_~",
                table: "availability_exceptions",
                newName: "IX_availability_exceptions_tenant_id_resource_id_start_utc_end~");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_tenant_id",
                table: "availability_exceptions",
                newName: "IX_availability_exceptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_resource_id",
                table: "availability_exceptions",
                newName: "IX_availability_exceptions_resource_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_tenant_id",
                table: "availability_calendars",
                newName: "IX_availability_calendars_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_resource_id_effective_from_effective_~",
                table: "availability_calendars",
                newName: "IX_availability_calendars_resource_id_effective_from_effective~");

            migrationBuilder.AddPrimaryKey(
                name: "PK_reservations",
                table: "reservations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_facilities",
                table: "facilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_blackouts",
                table: "blackouts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_venue_profiles",
                table: "venue_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_schedulable_resources",
                table: "schedulable_resources",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_resource_capacity_buckets",
                table: "resource_capacity_buckets",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_maintenance_blocks",
                table: "maintenance_blocks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_facility_resource_profiles",
                table: "facility_resource_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_capacity_ledger_entries",
                table: "capacity_ledger_entries",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_booking_status_histories",
                table: "booking_status_histories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_booking_requests",
                table: "booking_requests",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_booking_idempotency_records",
                table: "booking_idempotency_records",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_booking_holds",
                table: "booking_holds",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_availability_windows",
                table: "availability_windows",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_availability_exceptions",
                table: "availability_exceptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_availability_calendars",
                table: "availability_calendars",
                column: "id");

            migrationBuilder.CreateTable(
                name: "facility_resource_usage_type",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_resource_usage_type", x => x.id);
                    table.ForeignKey(
                        name: "FK_facility_resource_usage_type_facility_resource_profiles_fac~",
                        column: x => x.facility_resource_profile_id,
                        principalTable: "facility_resource_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_facility_resource_usage_type_facility_resource_profile_id_c~",
                table: "facility_resource_usage_type",
                columns: new[] { "facility_resource_profile_id", "code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_availability_calendars_schedulable_resources_resource_id",
                table: "availability_calendars",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_availability_exceptions_schedulable_resources_resource_id",
                table: "availability_exceptions",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_availability_windows_availability_calendars_availability_ca~",
                table: "availability_windows",
                column: "availability_calendar_id",
                principalTable: "availability_calendars",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_availability_windows_schedulable_resources_resource_id",
                table: "availability_windows",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blackouts_schedulable_resources_resource_id",
                table: "blackouts",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_booking_holds_booking_requests_booking_request_id",
                table: "booking_holds",
                column: "booking_request_id",
                principalTable: "booking_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_booking_holds_reservations_reservation_id",
                table: "booking_holds",
                column: "reservation_id",
                principalTable: "reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_booking_requests_reservations_reservation_id",
                table: "booking_requests",
                column: "reservation_id",
                principalTable: "reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_booking_status_histories_reservations_reservation_id",
                table: "booking_status_histories",
                column: "reservation_id",
                principalTable: "reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_capacity_ledger_entries_booking_holds_booking_hold_id",
                table: "capacity_ledger_entries",
                column: "booking_hold_id",
                principalTable: "booking_holds",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_capacity_ledger_entries_reservations_reservation_id",
                table: "capacity_ledger_entries",
                column: "reservation_id",
                principalTable: "reservations",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_capacity_ledger_entries_schedulable_resources_resource_id",
                table: "capacity_ledger_entries",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_facilities_venue_profiles_venue_profile_id",
                table: "facilities",
                column: "venue_profile_id",
                principalTable: "venue_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_facility_resource_profiles_facilities_facility_id",
                table: "facility_resource_profiles",
                column: "facility_id",
                principalTable: "facilities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_maintenance_blocks_schedulable_resources_resource_id",
                table: "maintenance_blocks",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reservations_schedulable_resources_resource_id",
                table: "reservations",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_resource_capacity_buckets_schedulable_resources_resource_id",
                table: "resource_capacity_buckets",
                column: "resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_schedulable_resources_schedulable_resources_parent_schedula~",
                table: "schedulable_resources",
                column: "parent_schedulable_resource_id",
                principalTable: "schedulable_resources",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
