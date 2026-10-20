using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class ReconcileVenueSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "SlotPolicy_TimeZoneId",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicyTimeZoneId");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicyStartIncrementMinutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicySlotDurationMinutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicy_AllowMultiSlot",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicyAllowMultiSlot");

            migrationBuilder.RenameColumn(
                name: "Capacity_OverbookingAllowed",
                schema: "venue",
                table: "SchedulableResources",
                newName: "CapacityOverbookingAllowed");

            migrationBuilder.RenameColumn(
                name: "Capacity_MaxConcurrentUsage",
                schema: "venue",
                table: "SchedulableResources",
                newName: "CapacityMaxConcurrentUsage");

            migrationBuilder.RenameColumn(
                name: "Capacity_AllocationMode",
                schema: "venue",
                table: "SchedulableResources",
                newName: "CapacityAllocationMode");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_TimeZoneId",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicyTimeZoneId");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_SetupBufferMinutes",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicySetupBufferMinutes");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_OpensAt",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicyOpensAt");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_Days",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicyDays");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_ClosesAt",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicyClosesAt");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicy_CleanupBufferMinutes",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicyCleanupBufferMinutes");

            migrationBuilder.AddColumn<bool>(
                name: "EnableGuestExperience",
                schema: "venue",
                table: "VenueProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ExposeCancellationToGuests",
                schema: "venue",
                table: "VenueProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ActorType",
                schema: "venue",
                table: "BookingStatusHistories",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GuestAccessId",
                schema: "venue",
                table: "BookingStatusHistories",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GuestReservationAccesses",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AllowedActions = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    LastAccessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AccessCount = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestReservationAccesses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestReservationAccesses_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ExpiresAtUtc_IsRevoked",
                schema: "venue",
                table: "GuestReservationAccesses",
                columns: new[] { "ExpiresAtUtc", "IsRevoked" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ReservationId",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "ReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId_ReservationId",
                schema: "venue",
                table: "GuestReservationAccesses",
                columns: new[] { "TenantId", "ReservationId" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TokenHash",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestReservationAccesses",
                schema: "venue");

            migrationBuilder.DropColumn(
                name: "EnableGuestExperience",
                schema: "venue",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "ExposeCancellationToGuests",
                schema: "venue",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "ActorType",
                schema: "venue",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "GuestAccessId",
                schema: "venue",
                table: "BookingStatusHistories");

            migrationBuilder.RenameColumn(
                name: "SlotPolicyTimeZoneId",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "SlotPolicyStartIncrementMinutes",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicy_StartIncrementMinutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicySlotDurationMinutes",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicy_SlotDurationMinutes");

            migrationBuilder.RenameColumn(
                name: "SlotPolicyAllowMultiSlot",
                schema: "venue",
                table: "SchedulableResources",
                newName: "SlotPolicy_AllowMultiSlot");

            migrationBuilder.RenameColumn(
                name: "CapacityOverbookingAllowed",
                schema: "venue",
                table: "SchedulableResources",
                newName: "Capacity_OverbookingAllowed");

            migrationBuilder.RenameColumn(
                name: "CapacityMaxConcurrentUsage",
                schema: "venue",
                table: "SchedulableResources",
                newName: "Capacity_MaxConcurrentUsage");

            migrationBuilder.RenameColumn(
                name: "CapacityAllocationMode",
                schema: "venue",
                table: "SchedulableResources",
                newName: "Capacity_AllocationMode");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicyTimeZoneId",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_TimeZoneId");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicySetupBufferMinutes",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_SetupBufferMinutes");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicyOpensAt",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_OpensAt");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicyDays",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_Days");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicyClosesAt",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_ClosesAt");

            migrationBuilder.RenameColumn(
                name: "OperatingPolicyCleanupBufferMinutes",
                schema: "venue",
                table: "FacilityResourceProfiles",
                newName: "OperatingPolicy_CleanupBufferMinutes");
        }
    }
}
