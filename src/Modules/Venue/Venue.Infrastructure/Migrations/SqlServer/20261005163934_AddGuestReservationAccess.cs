using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddGuestReservationAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EnableGuestExperience",
                table: "VenueProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ExposeCancellationToGuests",
                table: "VenueProfiles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ActorType",
                table: "BookingStatusHistories",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GuestAccessId",
                table: "BookingStatusHistories",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SchedulableResources",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SchedulableResources",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SchedulableResources",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotPolicy_TimeZoneId",
                table: "SchedulableResources",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GuestReservationAccesses",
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
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ExpiresAtUtc_IsRevoked",
                table: "GuestReservationAccesses",
                columns: new[] { "ExpiresAtUtc", "IsRevoked" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ReservationId",
                table: "GuestReservationAccesses",
                column: "ReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId",
                table: "GuestReservationAccesses",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId_ReservationId",
                table: "GuestReservationAccesses",
                columns: new[] { "TenantId", "ReservationId" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TokenHash",
                table: "GuestReservationAccesses",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestReservationAccesses");

            migrationBuilder.DropColumn(
                name: "ActorType",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "GuestAccessId",
                table: "BookingStatusHistories");

            migrationBuilder.DropColumn(
                name: "EnableGuestExperience",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "ExposeCancellationToGuests",
                table: "VenueProfiles");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "SchedulableResources");
        }
    }
}
