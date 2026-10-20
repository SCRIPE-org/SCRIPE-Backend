using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class ReconcileVenueSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityCalendars");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityExceptions");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_AVAILABILITY_CALENDAR_ID",
                schema: "VENUE",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityWindows");

            migrationBuilder.DropForeignKey(
                name: "FK_Blackouts_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "Blackouts");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_BookingRequests_BOOKING_REQUEST_ID",
                schema: "VENUE",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingHolds_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingHolds");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingRequests_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_BookingStatusHistories_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingStatusHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_BOOKING_HOLD_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUE_PROFILE_ID",
                schema: "VENUE",
                table: "Facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITY_ID",
                schema: "VENUE",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FACILITY_RESOURCE_PROFILE_ID",
                schema: "VENUE",
                table: "FacilityResourceUsageType");

            migrationBuilder.DropForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "MaintenanceBlocks");

            migrationBuilder.DropForeignKey(
                name: "FK_Reservations_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "Reservations");

            migrationBuilder.DropForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
                schema: "VENUE",
                table: "SchedulableResources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Reservations",
                schema: "VENUE",
                table: "Reservations");

            migrationBuilder.DropIndex(
                name: "IX_Reservations_TENANT_ID_RESERVATION_NUMBER",
                schema: "VENUE",
                table: "Reservations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Facilities",
                schema: "VENUE",
                table: "Facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Blackouts",
                schema: "VENUE",
                table: "Blackouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VenueProfiles",
                schema: "VENUE",
                table: "VenueProfiles");

            migrationBuilder.DropIndex(
                name: "IX_VenueProfiles_TENANT_ID_CODE",
                schema: "VENUE",
                table: "VenueProfiles");

            migrationBuilder.DropIndex(
                name: "IX_VenueProfiles_TENANT_ID_NAME",
                schema: "VENUE",
                table: "VenueProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SchedulableResources",
                schema: "VENUE",
                table: "SchedulableResources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ResourceCapacityBuckets",
                schema: "VENUE",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropIndex(
                name: "IX_ResourceCapacityBuckets_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC",
                schema: "VENUE",
                table: "ResourceCapacityBuckets");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OUTBOX_MESSAGES",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MaintenanceBlocks",
                schema: "VENUE",
                table: "MaintenanceBlocks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INBOX_MESSAGES",
                schema: "VENUE",
                table: "INBOX_MESSAGES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                schema: "VENUE",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CapacityLedgerEntries",
                schema: "VENUE",
                table: "CapacityLedgerEntries");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingStatusHistories",
                schema: "VENUE",
                table: "BookingStatusHistories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingRequests",
                schema: "VENUE",
                table: "BookingRequests");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingIdempotencyRecords",
                schema: "VENUE",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropIndex(
                name: "IX_BookingIdempotencyRecords_TENANT_ID_OPERATION_NAME_KEY",
                schema: "VENUE",
                table: "BookingIdempotencyRecords");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookingHolds",
                schema: "VENUE",
                table: "BookingHolds");

            migrationBuilder.DropIndex(
                name: "IX_BookingHolds_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "VENUE",
                table: "BookingHolds");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityWindows",
                schema: "VENUE",
                table: "AvailabilityWindows");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityExceptions",
                schema: "VENUE",
                table: "AvailabilityExceptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AvailabilityCalendars",
                schema: "VENUE",
                table: "AvailabilityCalendars");

            migrationBuilder.RenameTable(
                name: "Reservations",
                schema: "VENUE",
                newName: "RESERVATIONS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "Facilities",
                schema: "VENUE",
                newName: "FACILITIES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "Blackouts",
                schema: "VENUE",
                newName: "BLACKOUTS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                schema: "VENUE",
                newName: "VENUE_PROFILES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                schema: "VENUE",
                newName: "SCHEDULABLE_RESOURCES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "ResourceCapacityBuckets",
                schema: "VENUE",
                newName: "RESOURCE_CAPACITY_BUCKETS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                schema: "VENUE",
                newName: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "MaintenanceBlocks",
                schema: "VENUE",
                newName: "MAINTENANCE_BLOCKS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                schema: "VENUE",
                newName: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                schema: "VENUE",
                newName: "FACILITY_RESOURCE_PROFILES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "CapacityLedgerEntries",
                schema: "VENUE",
                newName: "CAPACITY_LEDGER_ENTRIES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingStatusHistories",
                schema: "VENUE",
                newName: "BOOKING_STATUS_HISTORIES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingRequests",
                schema: "VENUE",
                newName: "BOOKING_REQUESTS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingIdempotencyRecords",
                schema: "VENUE",
                newName: "BOOKING_IDEMPOTENCY_RECORDS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BookingHolds",
                schema: "VENUE",
                newName: "BOOKING_HOLDS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityWindows",
                schema: "VENUE",
                newName: "AVAILABILITY_WINDOWS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityExceptions",
                schema: "VENUE",
                newName: "AVAILABILITY_EXCEPTIONS",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AvailabilityCalendars",
                schema: "VENUE",
                newName: "AVAILABILITY_CALENDARS",
                newSchema: "VENUE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "STATUS",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "RESERVATION_NUMBER",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R");

            migrationBuilder.RenameColumn(
                name: "REQUESTED_START_UTC",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "REQUESTED_END_UTC",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C");

            migrationBuilder.RenameColumn(
                name: "QUANTITY",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "Q_U_A_N_T_I_T_Y");

            migrationBuilder.RenameColumn(
                name: "PRICE_SNAPSHOT_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "P_R_I_C_E__S_N_A_P_S_H_O_T__I_D");

            migrationBuilder.RenameColumn(
                name: "PAYER_PARTY_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "P_A_Y_E_R__P_A_R_T_Y__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CUSTOMER_PARTY_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "BOOKER_PARTY_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "B_O_O_K_E_R__P_A_R_T_Y__I_D");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_TENANT_ID_STATUS",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_S_T_A_T_U_S");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_TENANT_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_R_E_S_O_U_R_C_E__I_D_S_T_A_T_U_S_R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C_R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C");

            migrationBuilder.RenameIndex(
                name: "IX_Reservations_CUSTOMER_PARTY_ID",
                schema: "VENUE",
                table: "RESERVATIONS",
                newName: "IX_RESERVATIONS_C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "LABEL",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "L_A_B_E_L");

            migrationBuilder.RenameColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D");

            migrationBuilder.RenameColumn(
                name: "CODE",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILE_ID_CODE",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "IX_FacilityResourceUsageType_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D_C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "VENUE_PROFILE_ID",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "V_E_N_U_E__P_R_O_F_I_L_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "NAME",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "D_E_S_C_R_I_P_T_I_O_N");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CODE",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_VENUE_PROFILE_ID_CODE",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "IX_FACILITIES_V_E_N_U_E__P_R_O_F_I_L_E__I_D_C_O_D_E");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_TENANT_ID",
                schema: "VENUE",
                table: "FACILITIES",
                newName: "IX_FACILITIES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "VERSION",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE_ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "T_I_M_E__Z_O_N_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "START_UTC",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "REASON",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "R_E_A_S_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "HARD_BLOCK",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "H_A_R_D__B_L_O_C_K");

            migrationBuilder.RenameColumn(
                name: "END_UTC",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "E_N_D__U_T_C");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_TENANT_ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_Blackouts_RESOURCE_ID",
                schema: "VENUE",
                table: "BLACKOUTS",
                newName: "IX_BLACKOUTS_R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "SITE_ID",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "S_I_T_E__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "NAME",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "D_E_S_C_R_I_P_T_I_O_N");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CODE",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_TENANT_ID",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_SITE_ID",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_S_I_T_E__I_D");

            migrationBuilder.RenameColumn(
                name: "UNIT_COUNT",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "U_N_I_T__C_O_U_N_T");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_AT_UTC",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "P_U_B_L_I_S_H_E_D__A_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "PUBLICATION_STATUS",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "P_U_B_L_I_C_A_T_I_O_N__S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "PARENT_SCHEDULABLE_RESOURCE_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "NAMED_UNIT_LABEL",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "N_A_M_E_D__U_N_I_T__L_A_B_E_L");

            migrationBuilder.RenameColumn(
                name: "NAME",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_COMPOSITE",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "I_S__C_O_M_P_O_S_I_T_E");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "D_E_S_C_R_I_P_T_I_O_N");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ARCHIVED_AT_UTC",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "A_R_C_H_I_V_E_D__A_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "I_D");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_TimeZoneId",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "SLOT_POLICY__TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "SLOT_POLICY__START_INCREMENT_MINUTES");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "SLOT_POLICY__SLOT_DURATION_MINUTES");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_AllowMultiSlot",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "SLOT_POLICY__ALLOW_MULTI_SLOT");

            migrationBuilder.RenameColumn(
                name: "Capacity_OverbookingAllowed",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "CAPACITY__OVERBOOKING_ALLOWED");

            migrationBuilder.RenameColumn(
                name: "Capacity_MaxConcurrentUsage",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "CAPACITY__MAX_CONCURRENT_USAGE");

            migrationBuilder.RenameColumn(
                name: "Capacity_AllocationMode",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "CAPACITY__ALLOCATION_MODE");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_TENANT_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_FACILITY_RESOURCE_PROFILE_ID",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D");

            migrationBuilder.RenameColumn(
                name: "VERSION",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "UPDATED_AT_UTC",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "U_P_D_A_T_E_D__A_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CONSUMED_QUANTITY",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "C_O_N_S_U_M_E_D__Q_U_A_N_T_I_T_Y");

            migrationBuilder.RenameColumn(
                name: "BUCKET_START_UTC",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "B_U_C_K_E_T__S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_TENANT_ID",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_ResourceCapacityBuckets_RESOURCE_ID",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                newName: "IX_RESOURCE_CAPACITY_BUCKETS_R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TYPE",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "T_Y_P_E");

            migrationBuilder.RenameColumn(
                name: "RETRY_COUNT",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "R_E_T_R_Y__C_O_U_N_T");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_ON",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "P_R_O_C_E_S_S_E_D__O_N");

            migrationBuilder.RenameColumn(
                name: "OCCURRED_ON",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "O_C_C_U_R_R_E_D__O_N");

            migrationBuilder.RenameColumn(
                name: "ERROR",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "E_R_R_O_R");

            migrationBuilder.RenameColumn(
                name: "CONTENT",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "C_O_N_T_E_N_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                newName: "I_D");

            migrationBuilder.RenameColumn(
                name: "VERSION",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE_ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "T_I_M_E__Z_O_N_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "START_UTC",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "REASON",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "R_E_A_S_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "HARD_BLOCK",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "H_A_R_D__B_L_O_C_K");

            migrationBuilder.RenameColumn(
                name: "END_UTC",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "E_N_D__U_T_C");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_TENANT_ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_MaintenanceBlocks_RESOURCE_ID",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                newName: "IX_MAINTENANCE_BLOCKS_R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_ON",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                newName: "P_R_O_C_E_S_S_E_D__O_N");

            migrationBuilder.RenameColumn(
                name: "HANDLER_NAME",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                newName: "H_A_N_D_L_E_R__N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "EVENT_ID",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                newName: "E_V_E_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_KIND_CODE",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "R_E_S_O_U_R_C_E__K_I_N_D__C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "NAME",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "FACILITY_ID",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "F_A_C_I_L_I_T_Y__I_D");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "D_E_S_C_R_I_P_T_I_O_N");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CODE",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "I_D");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_TimeZoneId",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_SetupBufferMinutes",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__SETUP_BUFFER_MINUTES");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_OpensAt",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__OPENS_AT");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_Days",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__DAYS");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_ClosesAt",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__CLOSES_AT");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_CleanupBufferMinutes",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "OPERATING_POLICY__CLEANUP_BUFFER_MINUTES");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_TENANT_ID",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_FACILITY_ID_CODE",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__I_D_C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "RESERVATION_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "REASON",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "R_E_A_S_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DELTA_QUANTITY",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "D_E_L_T_A__Q_U_A_N_T_I_T_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "BUCKET_START_UTC",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "B_U_C_K_E_T__S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "BOOKING_HOLD_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "B_O_O_K_I_N_G__H_O_L_D__I_D");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_TENANT_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C_C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_RESERVATION_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_CapacityLedgerEntries_BOOKING_HOLD_ID",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                newName: "IX_CAPACITY_LEDGER_ENTRIES_B_O_O_K_I_N_G__H_O_L_D__I_D");

            migrationBuilder.RenameColumn(
                name: "TRANSITION_CODE",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "T_R_A_N_S_I_T_I_O_N__C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "TO_STATUS",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "T_O__S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESERVATION_ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "REASON",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "R_E_A_S_O_N");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "FROM_STATUS",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "F_R_O_M__S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CORRELATION_ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "C_O_R_R_E_L_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "ACTOR_ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "A_C_T_O_R__I_D");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "IX_BOOKING_STATUS_HISTORIES_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingStatusHistories_RESERVATION_ID_CREATED_AT",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                newName: "IX_BOOKING_STATUS_HISTORIES_R_E_S_E_R_V_A_T_I_O_N__I_D_C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESERVATION_ID",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "IX_BOOKING_REQUESTS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingRequests_RESERVATION_ID",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                newName: "IX_BOOKING_REQUESTS_R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "VALUE_TYPE_NAME",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "V_A_L_U_E__T_Y_P_E__N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "VALUE_JSON",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "V_A_L_U_E__J_S_O_N");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "OPERATION_NAME",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "O_P_E_R_A_T_I_O_N__N_A_M_E");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "KEY",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "K_E_Y");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESS",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "I_S__S_U_C_C_E_S_S");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "ERROR_TYPE",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "E_R_R_O_R__T_Y_P_E");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "E_R_R_O_R__M_E_S_S_A_G_E");

            migrationBuilder.RenameColumn(
                name: "ERROR_CODE",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "E_R_R_O_R__C_O_D_E");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingIdempotencyRecords_TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                newName: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "STATUS",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESERVATION_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCY_KEY",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "I_D_E_M_P_O_T_E_N_C_Y__K_E_Y");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT_UTC",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "E_X_P_I_R_E_S__A_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "BOOKING_REQUEST_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_TENANT_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_RESERVATION_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_EXPIRES_AT_UTC_STATUS",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_E_X_P_I_R_E_S__A_T__U_T_C_S_T_A_T_U_S");

            migrationBuilder.RenameIndex(
                name: "IX_BookingHolds_BOOKING_REQUEST_ID",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                newName: "IX_BOOKING_HOLDS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "START_LOCAL",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "S_T_A_R_T__L_O_C_A_L");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "END_LOCAL",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "E_N_D__L_O_C_A_L");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "DAY_OF_WEEK",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "D_A_Y__O_F__W_E_E_K");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CAPACITY_OVERRIDE",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "C_A_P_A_C_I_T_Y__O_V_E_R_R_I_D_E");

            migrationBuilder.RenameColumn(
                name: "AVAILABILITY_CALENDAR_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_RESOURCE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityWindows_AVAILABILITY_CALENDAR_ID",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                newName: "IX_AVAILABILITY_WINDOWS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "T_I_M_E__Z_O_N_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "START_UTC",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "S_T_A_R_T__U_T_C");

            migrationBuilder.RenameColumn(
                name: "SOURCE",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "S_O_U_R_C_E");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "REASON",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "R_E_A_S_O_N");

            migrationBuilder.RenameColumn(
                name: "PRIORITY",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "P_R_I_O_R_I_T_Y");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "MODE",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "M_O_D_E");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "END_UTC",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "E_N_D__U_T_C");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityExceptions_RESOURCE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                newName: "IX_AVAILABILITY_EXCEPTIONS_R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "VERSION",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "T_I_M_E__Z_O_N_E__I_D");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "T_E_N_A_N_T__I_D");

            migrationBuilder.RenameColumn(
                name: "STATUS",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "S_T_A_T_U_S");

            migrationBuilder.RenameColumn(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "R_O_W__V_E_R_S_I_O_N");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_ID",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "R_E_S_O_U_R_C_E__I_D");

            migrationBuilder.RenameColumn(
                name: "NOTES",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "N_O_T_E_S");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "M_O_D_I_F_I_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "M_O_D_I_F_I_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "I_S__D_E_L_E_T_E_D");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "I_S__A_C_T_I_V_E");

            migrationBuilder.RenameColumn(
                name: "EFFECTIVE_TO",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "E_F_F_E_C_T_I_V_E__T_O");

            migrationBuilder.RenameColumn(
                name: "EFFECTIVE_FROM",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "E_F_F_E_C_T_I_V_E__F_R_O_M");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "D_E_L_E_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "D_E_L_E_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "C_R_E_A_T_E_D__B_Y");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "C_R_E_A_T_E_D__A_T");

            migrationBuilder.RenameColumn(
                name: "ID",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_TENANT_ID",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "IX_AVAILABILITY_CALENDARS_T_E_N_A_N_T__I_D");

            migrationBuilder.RenameIndex(
                name: "IX_AvailabilityCalendars_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                newName: "IX_AVAILABILITY_CALENDARS_R_E_S_O_U_R_C_E__I_D_E_F_F_E_C_T_I_V_E__F_R_O_M_E_F_F_E_C_T_I_V_E__T_O_S_T_A_T_U_S");

            migrationBuilder.AlterColumn<byte[]>(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "FACILITIES",
                type: "RAW(2000)",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(8)",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                type: "RAW(2000)",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(8)",
                oldRowVersion: true);

            migrationBuilder.AddColumn<bool>(
                name: "E_N_A_B_L_E__G_U_E_S_T__E_X_P_E_R_I_E_N_C_E",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "E_X_P_O_S_E__C_A_N_C_E_L_L_A_T_I_O_N__T_O__G_U_E_S_T_S",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<byte[]>(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                type: "RAW(2000)",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(8)",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<byte[]>(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                type: "RAW(2000)",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(8)",
                oldRowVersion: true);

            migrationBuilder.AddColumn<string>(
                name: "A_C_T_O_R__T_Y_P_E",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "G_U_E_S_T__A_C_C_E_S_S__I_D",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_RESERVATIONS",
                schema: "VENUE",
                table: "RESERVATIONS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITIES",
                schema: "VENUE",
                table: "FACILITIES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BLACKOUTS",
                schema: "VENUE",
                table: "BLACKOUTS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VENUE_PROFILES",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RESOURCE_CAPACITY_BUCKETS",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MAINTENANCE_BLOCKS",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_I_N_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                columns: new[] { "E_V_E_N_T__I_D", "H_A_N_D_L_E_R__N_A_M_E" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CAPACITY_LEDGER_ENTRIES",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_STATUS_HISTORIES",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_REQUESTS",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_IDEMPOTENCY_RECORDS",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BOOKING_HOLDS",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_WINDOWS",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_EXCEPTIONS",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "I_D");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AVAILABILITY_CALENDARS",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                column: "I_D");

            migrationBuilder.CreateTable(
                name: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE",
                columns: table => new
                {
                    I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_E_N_A_N_T__I_D = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    R_E_S_E_R_V_A_T_I_O_N__I_D = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    T_O_K_E_N__H_A_S_H = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    E_X_P_I_R_E_S__A_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    I_S__R_E_V_O_K_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    R_E_V_O_K_E_D__A_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    R_E_V_O_K_E_D__R_E_A_S_O_N = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    A_L_L_O_W_E_D__A_C_T_I_O_N_S = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    L_A_S_T__A_C_C_E_S_S_E_D__A_T__U_T_C = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    A_C_C_E_S_S__C_O_U_N_T = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    I_S__D_E_L_E_T_E_D = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    I_S__A_C_T_I_V_E = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    D_E_L_E_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    D_E_L_E_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    N_O_T_E_S = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    C_R_E_A_T_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    C_R_E_A_T_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    M_O_D_I_F_I_E_D__A_T = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    M_O_D_I_F_I_E_D__B_Y = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S", x => x.I_D);
                    table.ForeignKey(
                        name: "FK_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                        column: x => x.R_E_S_E_R_V_A_T_I_O_N__I_D,
                        principalSchema: "VENUE",
                        principalTable: "RESERVATIONS",
                        principalColumn: "I_D",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R",
                schema: "VENUE",
                table: "RESERVATIONS",
                columns: new[] { "T_E_N_A_N_T__I_D", "R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_C_O_D_E",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                columns: new[] { "T_E_N_A_N_T__I_D", "C_O_D_E" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_N_A_M_E",
                schema: "VENUE",
                table: "VENUE_PROFILES",
                columns: new[] { "T_E_N_A_N_T__I_D", "N_A_M_E" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                columns: new[] { "T_E_N_A_N_T__I_D", "R_E_S_O_U_R_C_E__I_D", "B_U_C_K_E_T__S_T_A_R_T__U_T_C" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D_O_P_E_R_A_T_I_O_N__N_A_M_E_K_E_Y",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS",
                columns: new[] { "T_E_N_A_N_T__I_D", "O_P_E_R_A_T_I_O_N__N_A_M_E", "K_E_Y" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D_I_D_E_M_P_O_T_E_N_C_Y__K_E_Y",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                columns: new[] { "T_E_N_A_N_T__I_D", "I_D_E_M_P_O_T_E_N_C_Y__K_E_Y" },
                unique: true,
                filter: "\"T_E_N_A_N_T__I_D\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_E_X_P_I_R_E_S__A_T__U_T_C_I_S__R_E_V_O_K_E_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                columns: new[] { "E_X_P_I_R_E_S__A_T__U_T_C", "I_S__R_E_V_O_K_E_D" });

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D");

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "T_E_N_A_N_T__I_D");

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                columns: new[] { "T_E_N_A_N_T__I_D", "R_E_S_E_R_V_A_T_I_O_N__I_D" });

            migrationBuilder.CreateIndex(
                name: "IX_G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S_T_O_K_E_N__H_A_S_H",
                schema: "VENUE",
                table: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                column: "T_O_K_E_N__H_A_S_H",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                principalSchema: "VENUE",
                principalTable: "AVAILABILITY_CALENDARS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "BLACKOUTS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                principalSchema: "VENUE",
                principalTable: "BOOKING_REQUESTS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_HOLDS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_REQUESTS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_REQUESTS",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_B_O_O_K_I_N_G__H_O_L_D__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "B_O_O_K_I_N_G__H_O_L_D__I_D",
                principalSchema: "VENUE",
                principalTable: "BOOKING_HOLDS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                principalSchema: "VENUE",
                principalTable: "RESERVATIONS",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_V_E_N_U_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "FACILITIES",
                column: "V_E_N_U_E__P_R_O_F_I_L_E__I_D",
                principalSchema: "VENUE",
                principalTable: "VENUE_PROFILES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_F_A_C_I_L_I_T_Y__I_D",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "F_A_C_I_L_I_T_Y__I_D",
                principalSchema: "VENUE",
                principalTable: "FACILITIES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                column: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                principalSchema: "VENUE",
                principalTable: "FACILITY_RESOURCE_PROFILES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "RESERVATIONS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS",
                column: "R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES",
                column: "P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                principalSchema: "VENUE",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "I_D",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropForeignKey(
                name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropForeignKey(
                name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "BLACKOUTS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_HOLDS_BOOKING_REQUESTS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_HOLDS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_REQUESTS_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_REQUESTS");

            migrationBuilder.DropForeignKey(
                name: "FK_BOOKING_STATUS_HISTORIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_BOOKING_HOLDS_B_O_O_K_I_N_G__H_O_L_D__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_RESERVATIONS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_CAPACITY_LEDGER_ENTRIES_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_V_E_N_U_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "FACILITIES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_F_A_C_I_L_I_T_Y__I_D",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType");

            migrationBuilder.DropForeignKey(
                name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropForeignKey(
                name: "FK_RESERVATIONS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "RESERVATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_RESOURCE_CAPACITY_BUCKETS_SCHEDULABLE_RESOURCES_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropTable(
                name: "G_U_E_S_T__R_E_S_E_R_V_A_T_I_O_N__A_C_C_E_S_S_E_S",
                schema: "VENUE");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RESERVATIONS",
                schema: "VENUE",
                table: "RESERVATIONS");

            migrationBuilder.DropIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R",
                schema: "VENUE",
                table: "RESERVATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITIES",
                schema: "VENUE",
                table: "FACILITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BLACKOUTS",
                schema: "VENUE",
                table: "BLACKOUTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VENUE_PROFILES",
                schema: "VENUE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_C_O_D_E",
                schema: "VENUE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D_N_A_M_E",
                schema: "VENUE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                schema: "VENUE",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RESOURCE_CAPACITY_BUCKETS",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "RESOURCE_CAPACITY_BUCKETS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                table: "O_U_T_B_O_X__M_E_S_S_A_G_E_S");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MAINTENANCE_BLOCKS",
                schema: "VENUE",
                table: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_I_N_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                table: "I_N_B_O_X__M_E_S_S_A_G_E_S");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                schema: "VENUE",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CAPACITY_LEDGER_ENTRIES",
                schema: "VENUE",
                table: "CAPACITY_LEDGER_ENTRIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_STATUS_HISTORIES",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_REQUESTS",
                schema: "VENUE",
                table: "BOOKING_REQUESTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_IDEMPOTENCY_RECORDS",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS");

            migrationBuilder.DropIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D_O_P_E_R_A_T_I_O_N__N_A_M_E_K_E_Y",
                schema: "VENUE",
                table: "BOOKING_IDEMPOTENCY_RECORDS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BOOKING_HOLDS",
                schema: "VENUE",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropIndex(
                name: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D_I_D_E_M_P_O_T_E_N_C_Y__K_E_Y",
                schema: "VENUE",
                table: "BOOKING_HOLDS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_WINDOWS",
                schema: "VENUE",
                table: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_EXCEPTIONS",
                schema: "VENUE",
                table: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AVAILABILITY_CALENDARS",
                schema: "VENUE",
                table: "AVAILABILITY_CALENDARS");

            migrationBuilder.DropColumn(
                name: "E_N_A_B_L_E__G_U_E_S_T__E_X_P_E_R_I_E_N_C_E",
                schema: "VENUE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropColumn(
                name: "E_X_P_O_S_E__C_A_N_C_E_L_L_A_T_I_O_N__T_O__G_U_E_S_T_S",
                schema: "VENUE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropColumn(
                name: "A_C_T_O_R__T_Y_P_E",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropColumn(
                name: "G_U_E_S_T__A_C_C_E_S_S__I_D",
                schema: "VENUE",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.RenameTable(
                name: "RESERVATIONS",
                schema: "VENUE",
                newName: "Reservations",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "FACILITIES",
                schema: "VENUE",
                newName: "Facilities",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BLACKOUTS",
                schema: "VENUE",
                newName: "Blackouts",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "VENUE_PROFILES",
                schema: "VENUE",
                newName: "VenueProfiles",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "SCHEDULABLE_RESOURCES",
                schema: "VENUE",
                newName: "SchedulableResources",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "RESOURCE_CAPACITY_BUCKETS",
                schema: "VENUE",
                newName: "ResourceCapacityBuckets",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "O_U_T_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                newName: "OUTBOX_MESSAGES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "MAINTENANCE_BLOCKS",
                schema: "VENUE",
                newName: "MaintenanceBlocks",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "I_N_B_O_X__M_E_S_S_A_G_E_S",
                schema: "VENUE",
                newName: "INBOX_MESSAGES",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "FACILITY_RESOURCE_PROFILES",
                schema: "VENUE",
                newName: "FacilityResourceProfiles",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "CAPACITY_LEDGER_ENTRIES",
                schema: "VENUE",
                newName: "CapacityLedgerEntries",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BOOKING_STATUS_HISTORIES",
                schema: "VENUE",
                newName: "BookingStatusHistories",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BOOKING_REQUESTS",
                schema: "VENUE",
                newName: "BookingRequests",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BOOKING_IDEMPOTENCY_RECORDS",
                schema: "VENUE",
                newName: "BookingIdempotencyRecords",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "BOOKING_HOLDS",
                schema: "VENUE",
                newName: "BookingHolds",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_WINDOWS",
                schema: "VENUE",
                newName: "AvailabilityWindows",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_EXCEPTIONS",
                schema: "VENUE",
                newName: "AvailabilityExceptions",
                newSchema: "VENUE");

            migrationBuilder.RenameTable(
                name: "AVAILABILITY_CALENDARS",
                schema: "VENUE",
                newName: "AvailabilityCalendars",
                newSchema: "VENUE");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_T_U_S",
                schema: "VENUE",
                table: "Reservations",
                newName: "STATUS");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "Reservations",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_S_E_R_V_A_T_I_O_N__N_U_M_B_E_R",
                schema: "VENUE",
                table: "Reservations",
                newName: "RESERVATION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "Reservations",
                newName: "REQUESTED_START_UTC");

            migrationBuilder.RenameColumn(
                name: "R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C",
                schema: "VENUE",
                table: "Reservations",
                newName: "REQUESTED_END_UTC");

            migrationBuilder.RenameColumn(
                name: "Q_U_A_N_T_I_T_Y",
                schema: "VENUE",
                table: "Reservations",
                newName: "QUANTITY");

            migrationBuilder.RenameColumn(
                name: "P_R_I_C_E__S_N_A_P_S_H_O_T__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "PRICE_SNAPSHOT_ID");

            migrationBuilder.RenameColumn(
                name: "P_A_Y_E_R__P_A_R_T_Y__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "PAYER_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "Reservations",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "Reservations",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "Reservations",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "Reservations",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "Reservations",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "Reservations",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "CUSTOMER_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "Reservations",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "Reservations",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "B_O_O_K_E_R__P_A_R_T_Y__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "BOOKER_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D_S_T_A_T_U_S",
                schema: "VENUE",
                table: "Reservations",
                newName: "IX_Reservations_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "IX_Reservations_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_R_E_S_O_U_R_C_E__I_D_S_T_A_T_U_S_R_E_Q_U_E_S_T_E_D__S_T_A_R_T__U_T_C_R_E_Q_U_E_S_T_E_D__E_N_D__U_T_C",
                schema: "VENUE",
                table: "Reservations",
                newName: "IX_Reservations_RESOURCE_ID_STATUS_REQUESTED_START_UTC_REQUESTED_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_RESERVATIONS_C_U_S_T_O_M_E_R__P_A_R_T_Y__I_D",
                schema: "VENUE",
                table: "Reservations",
                newName: "IX_Reservations_CUSTOMER_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "L_A_B_E_L",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "LABEL");

            migrationBuilder.RenameColumn(
                name: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "CODE");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageType_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D_C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                newName: "IX_FacilityResourceUsageType_FACILITY_RESOURCE_PROFILE_ID_CODE");

            migrationBuilder.RenameColumn(
                name: "V_E_N_U_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "Facilities",
                newName: "VENUE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Facilities",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "Facilities",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "Facilities",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "N_A_M_E",
                schema: "VENUE",
                table: "Facilities",
                newName: "NAME");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "Facilities",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "Facilities",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "Facilities",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "Facilities",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_S_C_R_I_P_T_I_O_N",
                schema: "VENUE",
                table: "Facilities",
                newName: "DESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "Facilities",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "Facilities",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "Facilities",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "Facilities",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_O_D_E",
                schema: "VENUE",
                table: "Facilities",
                newName: "CODE");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "Facilities",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_V_E_N_U_E__P_R_O_F_I_L_E__I_D_C_O_D_E",
                schema: "VENUE",
                table: "Facilities",
                newName: "IX_Facilities_VENUE_PROFILE_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Facilities",
                newName: "IX_Facilities_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "Blackouts",
                newName: "VERSION");

            migrationBuilder.RenameColumn(
                name: "T_I_M_E__Z_O_N_E__I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "Blackouts",
                newName: "START_UTC");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "Blackouts",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_A_S_O_N",
                schema: "VENUE",
                table: "Blackouts",
                newName: "REASON");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "Blackouts",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "Blackouts",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "Blackouts",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "Blackouts",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "H_A_R_D__B_L_O_C_K",
                schema: "VENUE",
                table: "Blackouts",
                newName: "HARD_BLOCK");

            migrationBuilder.RenameColumn(
                name: "E_N_D__U_T_C",
                schema: "VENUE",
                table: "Blackouts",
                newName: "END_UTC");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "Blackouts",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "Blackouts",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "Blackouts",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "Blackouts",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "Blackouts",
                newName: "IX_Blackouts_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "IX_Blackouts_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BLACKOUTS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "Blackouts",
                newName: "IX_Blackouts_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_I_T_E__I_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "SITE_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "N_A_M_E",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "NAME");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_S_C_R_I_P_T_I_O_N",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "DESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_O_D_E",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "CODE");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_S_I_T_E__I_D",
                schema: "VENUE",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_SITE_ID");

            migrationBuilder.RenameColumn(
                name: "U_N_I_T__C_O_U_N_T",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "UNIT_COUNT");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "P_U_B_L_I_S_H_E_D__A_T__U_T_C",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "PUBLISHED_AT_UTC");

            migrationBuilder.RenameColumn(
                name: "P_U_B_L_I_C_A_T_I_O_N__S_T_A_T_U_S",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "PUBLICATION_STATUS");

            migrationBuilder.RenameColumn(
                name: "P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "N_A_M_E_D__U_N_I_T__L_A_B_E_L",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "NAMED_UNIT_LABEL");

            migrationBuilder.RenameColumn(
                name: "N_A_M_E",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "NAME");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__C_O_M_P_O_S_I_T_E",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IS_COMPOSITE");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "D_E_S_C_R_I_P_T_I_O_N",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "DESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "A_R_C_H_I_V_E_D__A_T__U_T_C",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "ARCHIVED_AT_UTC");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "ID");

            migrationBuilder.RenameColumn(
                name: "SLOT_POLICY__TIME_ZONE_ID",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "SlotPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "SLOT_POLICY__START_INCREMENT_MINUTES",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "SlotPolicy_StartIncrementMinutes");

            migrationBuilder.RenameColumn(
                name: "SLOT_POLICY__SLOT_DURATION_MINUTES",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "SlotPolicy_SlotDurationMinutes");

            migrationBuilder.RenameColumn(
                name: "SLOT_POLICY__ALLOW_MULTI_SLOT",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "SlotPolicy_AllowMultiSlot");

            migrationBuilder.RenameColumn(
                name: "CAPACITY__OVERBOOKING_ALLOWED",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "Capacity_OverbookingAllowed");

            migrationBuilder.RenameColumn(
                name: "CAPACITY__MAX_CONCURRENT_USAGE",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "Capacity_MaxConcurrentUsage");

            migrationBuilder.RenameColumn(
                name: "CAPACITY__ALLOCATION_MODE",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "Capacity_AllocationMode");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_P_A_R_E_N_T__S_C_H_E_D_U_L_A_B_L_E__R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_F_A_C_I_L_I_T_Y__R_E_S_O_U_R_C_E__P_R_O_F_I_L_E__I_D",
                schema: "VENUE",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "VERSION");

            migrationBuilder.RenameColumn(
                name: "U_P_D_A_T_E_D__A_T__U_T_C",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "UPDATED_AT_UTC");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_O_N_S_U_M_E_D__Q_U_A_N_T_I_T_Y",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "CONSUMED_QUANTITY");

            migrationBuilder.RenameColumn(
                name: "B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "BUCKET_START_UTC");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RESOURCE_CAPACITY_BUCKETS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                newName: "IX_ResourceCapacityBuckets_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "T_Y_P_E",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "TYPE");

            migrationBuilder.RenameColumn(
                name: "R_E_T_R_Y__C_O_U_N_T",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "RETRY_COUNT");

            migrationBuilder.RenameColumn(
                name: "P_R_O_C_E_S_S_E_D__O_N",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "PROCESSED_ON");

            migrationBuilder.RenameColumn(
                name: "O_C_C_U_R_R_E_D__O_N",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "OCCURRED_ON");

            migrationBuilder.RenameColumn(
                name: "E_R_R_O_R",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "ERROR");

            migrationBuilder.RenameColumn(
                name: "C_O_N_T_E_N_T",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "CONTENT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                newName: "ID");

            migrationBuilder.RenameColumn(
                name: "V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "VERSION");

            migrationBuilder.RenameColumn(
                name: "T_I_M_E__Z_O_N_E__I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "START_UTC");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_A_S_O_N",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "REASON");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "H_A_R_D__B_L_O_C_K",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "HARD_BLOCK");

            migrationBuilder.RenameColumn(
                name: "E_N_D__U_T_C",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "END_UTC");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MAINTENANCE_BLOCKS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                newName: "IX_MaintenanceBlocks_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "P_R_O_C_E_S_S_E_D__O_N",
                schema: "VENUE",
                table: "INBOX_MESSAGES",
                newName: "PROCESSED_ON");

            migrationBuilder.RenameColumn(
                name: "H_A_N_D_L_E_R__N_A_M_E",
                schema: "VENUE",
                table: "INBOX_MESSAGES",
                newName: "HANDLER_NAME");

            migrationBuilder.RenameColumn(
                name: "E_V_E_N_T__I_D",
                schema: "VENUE",
                table: "INBOX_MESSAGES",
                newName: "EVENT_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__K_I_N_D__C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "RESOURCE_KIND_CODE");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "N_A_M_E",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "NAME");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "F_A_C_I_L_I_T_Y__I_D",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "FACILITY_ID");

            migrationBuilder.RenameColumn(
                name: "D_E_S_C_R_I_P_T_I_O_N",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "DESCRIPTION");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "CODE");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "ID");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__TIME_ZONE_ID",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__SETUP_BUFFER_MINUTES",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_SetupBufferMinutes");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__OPENS_AT",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_OpensAt");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__DAYS",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_Days");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__CLOSES_AT",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_ClosesAt");

            migrationBuilder.RenameColumn(
                name: "OPERATING_POLICY__CLEANUP_BUFFER_MINUTES",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_CleanupBufferMinutes");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_F_A_C_I_L_I_T_Y__I_D_C_O_D_E",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_FACILITY_ID_CODE");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "RESERVATION_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_A_S_O_N",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "REASON");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_L_T_A__Q_U_A_N_T_I_T_Y",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "DELTA_QUANTITY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "B_U_C_K_E_T__S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "BUCKET_START_UTC");

            migrationBuilder.RenameColumn(
                name: "B_O_O_K_I_N_G__H_O_L_D__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "BOOKING_HOLD_ID");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_O_U_R_C_E__I_D_B_U_C_K_E_T__S_T_A_R_T__U_T_C_C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_RESOURCE_ID_BUCKET_START_UTC_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CAPACITY_LEDGER_ENTRIES_B_O_O_K_I_N_G__H_O_L_D__I_D",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                newName: "IX_CapacityLedgerEntries_BOOKING_HOLD_ID");

            migrationBuilder.RenameColumn(
                name: "T_R_A_N_S_I_T_I_O_N__C_O_D_E",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "TRANSITION_CODE");

            migrationBuilder.RenameColumn(
                name: "T_O__S_T_A_T_U_S",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "TO_STATUS");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "RESERVATION_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_A_S_O_N",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "REASON");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "F_R_O_M__S_T_A_T_U_S",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "FROM_STATUS");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_O_R_R_E_L_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "CORRELATION_ID");

            migrationBuilder.RenameColumn(
                name: "A_C_T_O_R__I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "ACTOR_ID");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_STATUS_HISTORIES_R_E_S_E_R_V_A_T_I_O_N__I_D_C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingStatusHistories",
                newName: "IX_BookingStatusHistories_RESERVATION_ID_CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "RESERVATION_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_REQUESTS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "IX_BookingRequests_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_REQUESTS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingRequests",
                newName: "IX_BookingRequests_RESERVATION_ID");

            migrationBuilder.RenameColumn(
                name: "V_A_L_U_E__T_Y_P_E__N_A_M_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "VALUE_TYPE_NAME");

            migrationBuilder.RenameColumn(
                name: "V_A_L_U_E__J_S_O_N",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "VALUE_JSON");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "O_P_E_R_A_T_I_O_N__N_A_M_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "OPERATION_NAME");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "K_E_Y",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "KEY");

            migrationBuilder.RenameColumn(
                name: "I_S__S_U_C_C_E_S_S",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "IS_SUCCESS");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "E_R_R_O_R__T_Y_P_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "ERROR_TYPE");

            migrationBuilder.RenameColumn(
                name: "E_R_R_O_R__M_E_S_S_A_G_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "E_R_R_O_R__C_O_D_E",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "ERROR_CODE");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_IDEMPOTENCY_RECORDS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                newName: "IX_BookingIdempotencyRecords_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_T_U_S",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "STATUS");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "RESERVATION_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "I_D_E_M_P_O_T_E_N_C_Y__K_E_Y",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IDEMPOTENCY_KEY");

            migrationBuilder.RenameColumn(
                name: "E_X_P_I_R_E_S__A_T__U_T_C",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "EXPIRES_AT_UTC");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "BOOKING_REQUEST_ID");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IX_BookingHolds_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_R_E_S_E_R_V_A_T_I_O_N__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IX_BookingHolds_RESERVATION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_E_X_P_I_R_E_S__A_T__U_T_C_S_T_A_T_U_S",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IX_BookingHolds_EXPIRES_AT_UTC_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_BOOKING_HOLDS_B_O_O_K_I_N_G__R_E_Q_U_E_S_T__I_D",
                schema: "VENUE",
                table: "BookingHolds",
                newName: "IX_BookingHolds_BOOKING_REQUEST_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_R_T__L_O_C_A_L",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "START_LOCAL");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "E_N_D__L_O_C_A_L",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "END_LOCAL");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "D_A_Y__O_F__W_E_E_K",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "DAY_OF_WEEK");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "C_A_P_A_C_I_T_Y__O_V_E_R_R_I_D_E",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "CAPACITY_OVERRIDE");

            migrationBuilder.RenameColumn(
                name: "A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "AVAILABILITY_CALENDAR_ID");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_WINDOWS_A_V_A_I_L_A_B_I_L_I_T_Y__C_A_L_E_N_D_A_R__I_D",
                schema: "VENUE",
                table: "AvailabilityWindows",
                newName: "IX_AvailabilityWindows_AVAILABILITY_CALENDAR_ID");

            migrationBuilder.RenameColumn(
                name: "T_I_M_E__Z_O_N_E__I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_R_T__U_T_C",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "START_UTC");

            migrationBuilder.RenameColumn(
                name: "S_O_U_R_C_E",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "SOURCE");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "R_E_A_S_O_N",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "REASON");

            migrationBuilder.RenameColumn(
                name: "P_R_I_O_R_I_T_Y",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "PRIORITY");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "M_O_D_E",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "MODE");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "E_N_D__U_T_C",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "END_UTC");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D_R_E_S_O_U_R_C_E__I_D_S_T_A_R_T__U_T_C_E_N_D__U_T_C",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                newName: "IX_AvailabilityExceptions_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "VERSION");

            migrationBuilder.RenameColumn(
                name: "T_I_M_E__Z_O_N_E__I_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "TIME_ZONE_ID");

            migrationBuilder.RenameColumn(
                name: "T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "S_T_A_T_U_S",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "STATUS");

            migrationBuilder.RenameColumn(
                name: "R_O_W__V_E_R_S_I_O_N",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "ROW_VERSION");

            migrationBuilder.RenameColumn(
                name: "R_E_S_O_U_R_C_E__I_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "N_O_T_E_S",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "NOTES");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "M_O_D_I_F_I_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "I_S__D_E_L_E_T_E_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "I_S__A_C_T_I_V_E",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "E_F_F_E_C_T_I_V_E__T_O",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "EFFECTIVE_TO");

            migrationBuilder.RenameColumn(
                name: "E_F_F_E_C_T_I_V_E__F_R_O_M",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "EFFECTIVE_FROM");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "D_E_L_E_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__B_Y",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "C_R_E_A_T_E_D__A_T",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "I_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_CALENDARS_T_E_N_A_N_T__I_D",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AVAILABILITY_CALENDARS_R_E_S_O_U_R_C_E__I_D_E_F_F_E_C_T_I_V_E__F_R_O_M_E_F_F_E_C_T_I_V_E__T_O_S_T_A_T_U_S",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                newName: "IX_AvailabilityCalendars_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS");

            migrationBuilder.AlterColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "Facilities",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(2000)");

            migrationBuilder.AlterColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "VenueProfiles",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(2000)");

            migrationBuilder.AlterColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "SchedulableResources",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(2000)");

            migrationBuilder.AlterColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                type: "RAW(8)",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "RAW(2000)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Reservations",
                schema: "VENUE",
                table: "Reservations",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Facilities",
                schema: "VENUE",
                table: "Facilities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Blackouts",
                schema: "VENUE",
                table: "Blackouts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VenueProfiles",
                schema: "VENUE",
                table: "VenueProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SchedulableResources",
                schema: "VENUE",
                table: "SchedulableResources",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ResourceCapacityBuckets",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OUTBOX_MESSAGES",
                schema: "VENUE",
                table: "OUTBOX_MESSAGES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MaintenanceBlocks",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INBOX_MESSAGES",
                schema: "VENUE",
                table: "INBOX_MESSAGES",
                columns: new[] { "EVENT_ID", "HANDLER_NAME" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CapacityLedgerEntries",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingStatusHistories",
                schema: "VENUE",
                table: "BookingStatusHistories",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingRequests",
                schema: "VENUE",
                table: "BookingRequests",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingIdempotencyRecords",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookingHolds",
                schema: "VENUE",
                table: "BookingHolds",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityWindows",
                schema: "VENUE",
                table: "AvailabilityWindows",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityExceptions",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AvailabilityCalendars",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_TENANT_ID_RESERVATION_NUMBER",
                schema: "VENUE",
                table: "Reservations",
                columns: new[] { "TENANT_ID", "RESERVATION_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TENANT_ID_CODE",
                schema: "VENUE",
                table: "VenueProfiles",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TENANT_ID_NAME",
                schema: "VENUE",
                table: "VenueProfiles",
                columns: new[] { "TENANT_ID", "NAME" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceCapacityBuckets_TENANT_ID_RESOURCE_ID_BUCKET_START_UTC",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                columns: new[] { "TENANT_ID", "RESOURCE_ID", "BUCKET_START_UTC" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BookingIdempotencyRecords_TENANT_ID_OPERATION_NAME_KEY",
                schema: "VENUE",
                table: "BookingIdempotencyRecords",
                columns: new[] { "TENANT_ID", "OPERATION_NAME", "KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "VENUE",
                table: "BookingHolds",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityCalendars_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityCalendars",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityExceptions_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityExceptions",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_AvailabilityCalendars_AVAILABILITY_CALENDAR_ID",
                schema: "VENUE",
                table: "AvailabilityWindows",
                column: "AVAILABILITY_CALENDAR_ID",
                principalSchema: "VENUE",
                principalTable: "AvailabilityCalendars",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AvailabilityWindows_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "AvailabilityWindows",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Blackouts_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "Blackouts",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_BookingRequests_BOOKING_REQUEST_ID",
                schema: "VENUE",
                table: "BookingHolds",
                column: "BOOKING_REQUEST_ID",
                principalSchema: "VENUE",
                principalTable: "BookingRequests",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingHolds_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingHolds",
                column: "RESERVATION_ID",
                principalSchema: "VENUE",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingRequests_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingRequests",
                column: "RESERVATION_ID",
                principalSchema: "VENUE",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BookingStatusHistories_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "BookingStatusHistories",
                column: "RESERVATION_ID",
                principalSchema: "VENUE",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_BookingHolds_BOOKING_HOLD_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                column: "BOOKING_HOLD_ID",
                principalSchema: "VENUE",
                principalTable: "BookingHolds",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_Reservations_RESERVATION_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                column: "RESERVATION_ID",
                principalSchema: "VENUE",
                principalTable: "Reservations",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CapacityLedgerEntries_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "CapacityLedgerEntries",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUE_PROFILE_ID",
                schema: "VENUE",
                table: "Facilities",
                column: "VENUE_PROFILE_ID",
                principalSchema: "VENUE",
                principalTable: "VenueProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITY_ID",
                schema: "VENUE",
                table: "FacilityResourceProfiles",
                column: "FACILITY_ID",
                principalSchema: "VENUE",
                principalTable: "Facilities",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FACILITY_RESOURCE_PROFILE_ID",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                column: "FACILITY_RESOURCE_PROFILE_ID",
                principalSchema: "VENUE",
                principalTable: "FacilityResourceProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MaintenanceBlocks_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "MaintenanceBlocks",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Reservations_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "Reservations",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ResourceCapacityBuckets_SchedulableResources_RESOURCE_ID",
                schema: "VENUE",
                table: "ResourceCapacityBuckets",
                column: "RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENT_SCHEDULABLE_RESOURCE_ID",
                schema: "VENUE",
                table: "SchedulableResources",
                column: "PARENT_SCHEDULABLE_RESOURCE_ID",
                principalSchema: "VENUE",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
