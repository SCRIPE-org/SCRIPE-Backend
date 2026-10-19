using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddGuestReservationAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "enable_guest_experience",
                table: "venue_profiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "expose_cancellation_to_guests",
                table: "venue_profiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "actor_type",
                table: "booking_status_histories",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "guest_access_id",
                table: "booking_status_histories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SlotPolicy_AllowMultiSlot",
                table: "schedulable_resources",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "schedulable_resources",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "schedulable_resources",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotPolicy_TimeZoneId",
                table: "schedulable_resources",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "guest_reservation_accesses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_revoked = table.Column<bool>(type: "boolean", nullable: false),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    allowed_actions = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    last_accessed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    access_count = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guest_reservation_accesses", x => x.id);
                    table.ForeignKey(
                        name: "FK_guest_reservation_accesses_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_guest_reservation_accesses_expires_at_utc_is_revoked",
                table: "guest_reservation_accesses",
                columns: new[] { "expires_at_utc", "is_revoked" });

            migrationBuilder.CreateIndex(
                name: "IX_guest_reservation_accesses_reservation_id",
                table: "guest_reservation_accesses",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "IX_guest_reservation_accesses_tenant_id",
                table: "guest_reservation_accesses",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_guest_reservation_accesses_tenant_id_reservation_id",
                table: "guest_reservation_accesses",
                columns: new[] { "tenant_id", "reservation_id" });

            migrationBuilder.CreateIndex(
                name: "IX_guest_reservation_accesses_token_hash",
                table: "guest_reservation_accesses",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "guest_reservation_accesses");

            migrationBuilder.DropColumn(
                name: "actor_type",
                table: "booking_status_histories");

            migrationBuilder.DropColumn(
                name: "guest_access_id",
                table: "booking_status_histories");

            migrationBuilder.DropColumn(
                name: "enable_guest_experience",
                table: "venue_profiles");

            migrationBuilder.DropColumn(
                name: "expose_cancellation_to_guests",
                table: "venue_profiles");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "schedulable_resources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "schedulable_resources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "schedulable_resources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "schedulable_resources");
        }
    }
}
