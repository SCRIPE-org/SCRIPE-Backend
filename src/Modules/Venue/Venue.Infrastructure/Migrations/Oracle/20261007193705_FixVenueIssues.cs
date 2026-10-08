using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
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
                name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_CALENDARS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_AVAILABILITY_CALENDAR_ID",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropForeignKey(
                name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "BLACKOUTS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_BOOKING_REQUEST_ID",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_HOLDS_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_REQUESTS_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_REQUESTS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_BOOKING_HOLD_ID",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_RESERVATION_ID",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_VENUE_PROFILE_ID",
                table: "FACILITIES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_FACILITY_ID",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropForeignKey(
                name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropForeignKey(
                name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "RESERVATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropTable(
                name: "FACILITY_RESOURCE_USAGE_TYPE");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RESERVATIONS",
                table: "RESERVATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITIES",
                table: "FACILITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BLACKOUTS",
                table: "BLACKOUTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VENUE_PROFILES",
                table: "VENUE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RESOURCE_CAPACITY_BUCKETS",
                table: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MAINTENANCE_BLOCKS",
                table: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CAPACITY_LEDGER_ENTRIES",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_STATUS_HISTORIES",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_REQUESTS",
                table: "BOOKING_REQUESTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_IDEMPOTENCY_RECORDS",
                table: "BOOKING_IDEMPOTENCY_RECORDS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_HOLDS",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_WINDOWS",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_EXCEPTIONS",
                table: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_CALENDARS",
                table: "AVAILABILITY_CALENDARS");

            migrationBuilder.RenameTable(
                name: "RESERVATIONS",
                newName: "Reservations");

            migrationBuilder.RenameTable(
                name: "FACILITIES",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "BLACKOUTS",
                newName: "Blackouts");

            migrationBuilder.RenameTable(
                name: "VENUE_PROFILES",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "SCHEDULABLE_RESOURCES",
                newName: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "RESOURCE_CAPACITY_BUCKETS",
                newName: "ResourceCapacityBuckets");

            migrationBuilder.RenameTable(
                name: "MAINTENANCE_BLOCKS",
                newName: "MaintenanceBlocks");

            migrationBuilder.RenameTable(
                name: "FACILITY_RESOURCE_PROFILES",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "CAPACITY_LEDGER_ENTRIES",
                newName: "CapacityLedgerEntries");

            migrationBuilder.RenameTable(
                name: "BOOKING_STATUS_HISTORIES",
                newName: "BookingStatusHistories");

            migrationBuilder.RenameTable(
                name: "BOOKING_REQUESTS",
                newName: "BookingRequests");

            migrationBuilder.RenameTable(
                name: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "BookingIdempotencyRecords");

            migrationBuilder.RenameTable(
                name: "BOOKING_HOLDS",
                newName: "BookingHolds");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_WINDOWS",
                newName: "AvailabilityWindows");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_EXCEPTIONS",
                newName: "AvailabilityExceptions");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_CALENDARS",
                newName: "AvailabilityCalendars");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_TENANT_ID_STATUS",
                table: "Reservations",
                newName: "IX_Reservations_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_TENANT_ID_RESERVATION_NUMBER",
                table: "Reservations",
                newName: "IX_Reservations_TENANT_ID_RESERVATION_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_TENANT_ID",
                table: "Reservations",
                newName: "IX_Reservations_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC",
                table: "Reservations",
                newName: "IX_Reservations_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_CUSTOMER_PARTY_ID",
                table: "Reservations",
                newName: "IX_Reservations_CUSTOMER_PARTY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_VENUE_PROFILE_ID_CODE",
                table: "Facilities",
                newName: "IX_Facilities_VENUE_PROFILE_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_TENANT_ID",
                table: "Facilities",
                newName: "IX_Facilities_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "Blackouts",
                newName: "IX_Blackouts_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_TENANT_ID",
                table: "Blackouts",
                newName: "IX_Blackouts_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_RESOURCE_ID",
                table: "Blackouts",
                newName: "IX_Blackouts_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_NAME",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_TENANT_ID_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_CODE",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_TENANT_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_SITE_ID",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_SITE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_TENANT_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_FACILITY_RESOURCE_PROFILE_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_RESOURCE_ID",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_TENANT_ID",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_RESOURCE_ID",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_TENANT_ID",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_FACILITY_ID_CODE",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_FACILITY_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_TENANT_ID",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_RESERVATION_ID",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLD_ID",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_BOOKING_HOLD_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_TENANT_ID",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_RESERVATION_ID_CREATED_AT",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_RESERVATION_ID_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_REQUESTS_TENANT_ID",
                table: "BookingRequests",
                newName: "IX_BookingRequests_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_REQUESTS_RESERVATION_ID",
                table: "BookingRequests",
                newName: "IX_BookingRequests_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID_OPERATION_NAME_KEY",
                table: "BookingIdempotencyRecords",
                newName: "IX_BookingIdempotencyRecords_TENANT_ID_OPERATION_NAME_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID",
                table: "BookingIdempotencyRecords",
                newName: "IX_BookingIdempotencyRecords_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "BookingHolds",
                newName: "IX_BookingHolds_TENANT_ID_IDEMPOTENCY_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_TENANT_ID",
                table: "BookingHolds",
                newName: "IX_BookingHolds_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_RESERVATION_ID",
                table: "BookingHolds",
                newName: "IX_BookingHolds_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_EXPIRES_AT_UTC_STATUS",
                table: "BookingHolds",
                newName: "IX_BookingHolds_EXPIRES_AT_UTC_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_BOOKING_REQUEST_ID",
                table: "BookingHolds",
                newName: "IX_BookingHolds_BOOKING_REQUEST_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_TENANT_ID",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_RESOURCE_ID",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDAR_ID",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_AVAILABILITY_CALENDAR_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_RESOURCE_ID",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_CALENDARS_TENANT_ID",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_CALENDARS_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS");

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "Reservations",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "Facilities",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "Blackouts",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "VenueProfiles",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "SchedulableResources",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "ResourceCapacityBuckets",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "MaintenanceBlocks",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "FacilityResourceProfiles",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "CapacityLedgerEntries",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "BookingStatusHistories",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "BookingRequests",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "BookingIdempotencyRecords",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "BookingHolds",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "AvailabilityWindows",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "AvailabilityExceptions",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                table: "AvailabilityCalendars",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Reservations",
                table: "Reservations",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Blackouts",
                table: "Blackouts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ResourceCapacityBuckets",
                table: "ResourceCapacityBuckets",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MaintenanceBlocks",
                table: "MaintenanceBlocks",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CapacityLedgerEntries",
                table: "CapacityLedgerEntries",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingStatusHistories",
                table: "BookingStatusHistories",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingRequests",
                table: "BookingRequests",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingIdempotencyRecords",
                table: "BookingIdempotencyRecords",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingHolds",
                table: "BookingHolds",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityWindows",
                table: "AvailabilityWindows",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityExceptions",
                table: "AvailabilityExceptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityCalendars",
                table: "AvailabilityCalendars",
                column: "ID");

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageType",
                columns: table => new
                {
                    ID = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    LABEL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageType", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FACILITY_RESOURCE_PROFILE_ID",
                        column: x => x.FACILITY_RESOURCE_PROFILE_ID,
                        principalTable: "FacilityResourceProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILE_ID_CODE",
                table: "FacilityResourceUsageType",
                columns: new[] { "FACILITY_RESOURCE_PROFILE_ID", "CODE" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityCalendars",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityExceptions",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_AVAILABILITY_CALENDAR_ID",
                table: "AvailabilityWindows",
                column: "AVAILABILITY_CALENDAR_ID",
                principalTable: "AvailabilityCalendars",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityWindows",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Blackouts_SchedulableResources_RESOURCE_ID",
                table: "Blackouts",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_BookingRequests_BOOKING_REQUEST_ID",
                table: "BookingHolds",
                column: "BOOKING_REQUEST_ID",
                principalTable: "BookingRequests",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_Reservations_RESERVATION_ID",
                table: "BookingHolds",
                column: "RESERVATION_ID",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingRequests_Reservations_RESERVATION_ID",
                table: "BookingRequests",
                column: "RESERVATION_ID",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingStatusHistories_Reservations_RESERVATION_ID",
                table: "BookingStatusHistories",
                column: "RESERVATION_ID",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_BOOKING_HOLD_ID",
                table: "CapacityLedgerEntries",
                column: "BOOKING_HOLD_ID",
                principalTable: "BookingHolds",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_RESERVATION_ID",
                table: "CapacityLedgerEntries",
                column: "RESERVATION_ID",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_RESOURCE_ID",
                table: "CapacityLedgerEntries",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUE_PROFILE_ID",
                table: "Facilities",
                column: "VENUE_PROFILE_ID",
                principalTable: "VenueProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITY_ID",
                table: "FacilityResourceProfiles",
                column: "FACILITY_ID",
                principalTable: "Facilities",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_RESOURCE_ID",
                table: "MaintenanceBlocks",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Reservations_SchedulableResources_RESOURCE_ID",
                table: "Reservations",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_RESOURCE_ID",
                table: "ResourceCapacityBuckets",
                column: "RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SchedulableResources",
                column: "PARENT_SCHEDULABLE_RESOURCE_ID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityCalendars");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityExceptions");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_AVAILABILITY_CALENDAR_ID",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_RESOURCE_ID",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_Blackouts_SchedulableResources_RESOURCE_ID",
                table: "Blackouts");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_BookingRequests_BOOKING_REQUEST_ID",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_Reservations_RESERVATION_ID",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingRequests_Reservations_RESERVATION_ID",
                table: "BookingRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingStatusHistories_Reservations_RESERVATION_ID",
                table: "BookingStatusHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_BOOKING_HOLD_ID",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_RESERVATION_ID",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_RESOURCE_ID",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUE_PROFILE_ID",
                table: "Facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITY_ID",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_RESOURCE_ID",
                table: "MaintenanceBlocks");

            migrationBuilder.DropForeignKey(
                name: "FK_Reservations_SchedulableResources_RESOURCE_ID",
                table: "Reservations");

            migrationBuilder.DropForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_RESOURCE_ID",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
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
                name: "ROW_VERSION",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "Facilities");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "Blackouts");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "MaintenanceBlocks");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "BookingRequests");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "BookingHolds");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "AvailabilityWindows");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "AvailabilityExceptions");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                table: "AvailabilityCalendars");

            migrationBuilder.RenameTable(
                name: "Reservations",
                newName: "RESERVATIONS");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "FACILITIES");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                newName: "BLACKOUTS");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "VENUE_PROFILES");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "SCHEDULABLE_RESOURCES");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                newName: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                newName: "MAINTENANCE_BLOCKS");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                newName: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                newName: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                newName: "BOOKING_REQUESTS");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                newName: "BOOKING_IDEMPOTENCY_RECORDS");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                newName: "BOOKING_HOLDS");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                newName: "AVAILABILITY_WINDOWS");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                newName: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                newName: "AVAILABILITY_CALENDARS");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_TENANT_ID_STATUS",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_TENANT_ID_RESERVATION_NUMBER",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_TENANT_ID_RESERVATION_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_TENANT_ID",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_CUSTOMER_PARTY_ID",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_CUSTOMER_PARTY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_VENUE_PROFILE_ID_CODE",
                table: "FACILITIES",
                newName: "IX_FACILITIES_VENUE_PROFILE_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_TENANT_ID",
                table: "FACILITIES",
                newName: "IX_FACILITIES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_TENANT_ID",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_RESOURCE_ID",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_TENANT_ID_NAME",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_TENANT_ID_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_TENANT_ID_CODE",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_TENANT_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_TENANT_ID",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_SITE_ID",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_SITE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_TENANT_ID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_FACILITY_RESOURCE_PROFILE_ID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_TENANT_ID",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "IX_RESOURCE_CAPACITY_BUCKETS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_RESOURCE_ID",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "IX_RESOURCE_CAPACITY_BUCKETS_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_TENANT_ID",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_RESOURCE_ID",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_TENANT_ID",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_FACILITY_ID_CODE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_FACILITY_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_TENANT_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_RESERVATION_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_BOOKING_HOLD_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLD_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_TENANT_ID",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "IX_BOOKING_STATUS_HISTORIES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_RESERVATION_ID_CREATED_AT",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "IX_BOOKING_STATUS_HISTORIES_RESERVATION_ID_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_TENANT_ID",
                table: "BOOKING_REQUESTS",
                newName: "IX_BOOKING_REQUESTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_RESERVATION_ID",
                table: "BOOKING_REQUESTS",
                newName: "IX_BOOKING_REQUESTS_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingIdempotencyRecords_TENANT_ID_OPERATION_NAME_KEY",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID_OPERATION_NAME_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_BookingIdempotencyRecords_TENANT_ID",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "IX_BOOKING_IDEMPOTENCY_RECORDS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_TENANT_ID_IDEMPOTENCY_KEY",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_TENANT_ID_IDEMPOTENCY_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_TENANT_ID",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_RESERVATION_ID",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_EXPIRES_AT_UTC_STATUS",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_EXPIRES_AT_UTC_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_BOOKING_REQUEST_ID",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_BOOKING_REQUEST_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_TENANT_ID",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_RESOURCE_ID",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_AVAILABILITY_CALENDAR_ID",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDAR_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_TENANT_ID",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_RESOURCE_ID",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_TENANT_ID",
                table: "AVAILABILITY_CALENDARS",
                newName: "IX_AVAILABILITY_CALENDARS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS",
                table: "AVAILABILITY_CALENDARS",
                newName: "IX_AVAILABILITY_CALENDARS_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RESERVATIONS",
                table: "RESERVATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITIES",
                table: "FACILITIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BLACKOUTS",
                table: "BLACKOUTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VENUE_PROFILES",
                table: "VENUE_PROFILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                table: "SCHEDULABLE_RESOURCES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RESOURCE_CAPACITY_BUCKETS",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MAINTENANCE_BLOCKS",
                table: "MAINTENANCE_BLOCKS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CAPACITY_LEDGER_ENTRIES",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_STATUS_HISTORIES",
                table: "BOOKING_STATUS_HISTORIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_REQUESTS",
                table: "BOOKING_REQUESTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_IDEMPOTENCY_RECORDS",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_HOLDS",
                table: "BOOKING_HOLDS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_WINDOWS",
                table: "AVAILABILITY_WINDOWS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_EXCEPTIONS",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_CALENDARS",
                table: "AVAILABILITY_CALENDARS",
                column: "ID");

            migrationBuilder.CreateTable(
                name: "FACILITY_RESOURCE_USAGE_TYPE",
                columns: table => new
                {
                    ID = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LABEL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FACILITY_RESOURCE_USAGE_TYPE", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILES_FACILITY_RESOURCE_PROFILE_ID",
                        column: x => x.FACILITY_RESOURCE_PROFILE_ID,
                        principalTable: "FACILITY_RESOURCE_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILE_ID_CODE",
                table: "FACILITY_RESOURCE_USAGE_TYPE",
                columns: new[] { "FACILITY_RESOURCE_PROFILE_ID", "CODE" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_CALENDARS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_AVAILABILITY_CALENDAR_ID",
                table: "AVAILABILITY_WINDOWS",
                column: "AVAILABILITY_CALENDAR_ID",
                principalTable: "AVAILABILITY_CALENDARS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "AVAILABILITY_WINDOWS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "BLACKOUTS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_BOOKING_REQUEST_ID",
                table: "BOOKING_HOLDS",
                column: "BOOKING_REQUEST_ID",
                principalTable: "BOOKING_REQUESTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_HOLDS_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_HOLDS",
                column: "RESERVATION_ID",
                principalTable: "RESERVATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_REQUESTS_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_REQUESTS",
                column: "RESERVATION_ID",
                principalTable: "RESERVATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_RESERVATION_ID",
                table: "BOOKING_STATUS_HISTORIES",
                column: "RESERVATION_ID",
                principalTable: "RESERVATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_BOOKING_HOLD_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "BOOKING_HOLD_ID",
                principalTable: "BOOKING_HOLDS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_RESERVATION_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "RESERVATION_ID",
                principalTable: "RESERVATIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_VENUE_PROFILE_ID",
                table: "FACILITIES",
                column: "VENUE_PROFILE_ID",
                principalTable: "VENUE_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_FACILITY_ID",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "FACILITY_ID",
                principalTable: "FACILITIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "MAINTENANCE_BLOCKS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "RESERVATIONS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SCHEDULABLE_RESOURCES",
                column: "PARENT_SCHEDULABLE_RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
