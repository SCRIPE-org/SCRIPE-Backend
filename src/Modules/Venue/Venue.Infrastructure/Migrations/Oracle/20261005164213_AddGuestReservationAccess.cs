using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddGuestReservationAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ENABLE_GUEST_EXPERIENCE",
                table: "VENUE_PROFILES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EXPOSE_CANCELLATION_TO_GUESTS",
                table: "VENUE_PROFILES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ACTOR_TYPE",
                table: "BOOKING_STATUS_HISTORIES",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GUEST_ACCESS_ID",
                table: "BOOKING_STATUS_HISTORIES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(1)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotPolicy_TimeZoneId",
                table: "SCHEDULABLE_RESOURCES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GUEST_RESERVATION_ACCESSES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TOKEN_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_REVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ALLOWED_ACTIONS = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    LAST_ACCESSED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCESS_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GUEST_RESERVATION_ACCESSES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GUEST_RESERVATION_ACCESSES_RESERVATIONS_RESERVATION_ID",
                        column: x => x.RESERVATION_ID,
                        principalTable: "RESERVATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_EXPIRES_AT_UTC_IS_REVOKED",
                table: "GUEST_RESERVATION_ACCESSES",
                columns: new[] { "EXPIRES_AT_UTC", "IS_REVOKED" });

            migrationBuilder.CreateIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_RESERVATION_ID",
                table: "GUEST_RESERVATION_ACCESSES",
                column: "RESERVATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_TENANT_ID",
                table: "GUEST_RESERVATION_ACCESSES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_TENANT_ID_RESERVATION_ID",
                table: "GUEST_RESERVATION_ACCESSES",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GUEST_RESERVATION_ACCESSES_TOKEN_HASH",
                table: "GUEST_RESERVATION_ACCESSES",
                column: "TOKEN_HASH",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GUEST_RESERVATION_ACCESSES");

            migrationBuilder.DropColumn(
                name: "ACTOR_TYPE",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropColumn(
                name: "GUEST_ACCESS_ID",
                table: "BOOKING_STATUS_HISTORIES");

            migrationBuilder.DropColumn(
                name: "ENABLE_GUEST_EXPERIENCE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropColumn(
                name: "EXPOSE_CANCELLATION_TO_GUESTS",
                table: "VENUE_PROFILES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "SCHEDULABLE_RESOURCES");
        }
    }
}
