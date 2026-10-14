using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddVenueConcurrencyTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "schedulable_resources",
                newName: "time_zone_id");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "schedulable_resources",
                newName: "start_increment_minutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "schedulable_resources",
                newName: "slot_duration_minutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "schedulable_resources",
                newName: "allow_multi_slot");

            migrationBuilder.RenameColumn(
                name: "Capacity_OverbookingAllowed",
                table: "schedulable_resources",
                newName: "overbooking_allowed");

            migrationBuilder.RenameColumn(
                name: "Capacity_MaxConcurrentUsage",
                table: "schedulable_resources",
                newName: "max_concurrent_usage");

            migrationBuilder.RenameColumn(
                name: "Capacity_AllocationMode",
                table: "schedulable_resources",
                newName: "allocation_mode");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_TimeZoneId",
                table: "facility_resource_profiles",
                newName: "operating_policy__time_zone_id");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_SetupBufferMinutes",
                table: "facility_resource_profiles",
                newName: "operating_policy__setup_buffer_minutes");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_OpensAt",
                table: "facility_resource_profiles",
                newName: "operating_policy__opens_at");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_Days",
                table: "facility_resource_profiles",
                newName: "operating_policy__days");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_ClosesAt",
                table: "facility_resource_profiles",
                newName: "operating_policy__closes_at");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_CleanupBufferMinutes",
                table: "facility_resource_profiles",
                newName: "operating_policy__cleanup_buffer_minutes");

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "venue_profiles",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "schedulable_resources",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "facility_resource_profiles",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "facilities",
                type: "bytea",
                nullable: false,
                defaultValue: new byte[0]);

            // Backfill existing records with unique 16-byte hashes to ensure non-empty concurrency tokens
            migrationBuilder.Sql("UPDATE venue_profiles SET row_version = decode(md5(random()::text || id::text), 'hex') WHERE octet_length(row_version) = 0;");
            migrationBuilder.Sql("UPDATE schedulable_resources SET row_version = decode(md5(random()::text || id::text), 'hex') WHERE octet_length(row_version) = 0;");
            migrationBuilder.Sql("UPDATE facility_resource_profiles SET row_version = decode(md5(random()::text || id::text), 'hex') WHERE octet_length(row_version) = 0;");
            migrationBuilder.Sql("UPDATE facilities SET row_version = decode(md5(random()::text || id::text), 'hex') WHERE octet_length(row_version) = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "row_version",
                table: "venue_profiles");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "schedulable_resources");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "facility_resource_profiles");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "facilities");

            migrationBuilder.RenameColumn(
                name: "time_zone_id",
                table: "schedulable_resources",
                newName: "SlotPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "start_increment_minutes",
                table: "schedulable_resources",
                newName: "SlotPolicy_StartIncrementMinutes");

            migrationBuilder.RenameColumn(
                name: "slot_duration_minutes",
                table: "schedulable_resources",
                newName: "SlotPolicy_SlotDurationMinutes");

            migrationBuilder.RenameColumn(
                name: "overbooking_allowed",
                table: "schedulable_resources",
                newName: "Capacity_OverbookingAllowed");

            migrationBuilder.RenameColumn(
                name: "max_concurrent_usage",
                table: "schedulable_resources",
                newName: "Capacity_MaxConcurrentUsage");

            migrationBuilder.RenameColumn(
                name: "allow_multi_slot",
                table: "schedulable_resources",
                newName: "SlotPolicy_AllowMultiSlot");

            migrationBuilder.RenameColumn(
                name: "allocation_mode",
                table: "schedulable_resources",
                newName: "Capacity_AllocationMode");

            migrationBuilder.RenameColumn(
                name: "operating_policy__time_zone_id",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "operating_policy__setup_buffer_minutes",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_SetupBufferMinutes");

            migrationBuilder.RenameColumn(
                name: "operating_policy__opens_at",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_OpensAt");

            migrationBuilder.RenameColumn(
                name: "operating_policy__days",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_Days");

            migrationBuilder.RenameColumn(
                name: "operating_policy__closes_at",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_ClosesAt");

            migrationBuilder.RenameColumn(
                name: "operating_policy__cleanup_buffer_minutes",
                table: "facility_resource_profiles",
                newName: "OperatingPolicy_CleanupBufferMinutes");
        }
    }
}
