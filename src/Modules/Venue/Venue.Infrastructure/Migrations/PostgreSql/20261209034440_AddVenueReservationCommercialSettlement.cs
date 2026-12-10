using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddVenueReservationCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "external_settlement_confirmed_at_utc",
                schema: "venue",
                table: "reservations",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "external_settlement_confirmed_by_actor_id",
                schema: "venue",
                table: "reservations",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "external_settlement_reference",
                schema: "venue",
                table: "reservations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "external_settlement_status",
                schema: "venue",
                table: "reservations",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "settlement_mode",
                schema: "venue",
                table: "reservations",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "external_settlement_confirmed_at_utc",
                schema: "venue",
                table: "reservations"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_confirmed_by_actor_id",
                schema: "venue",
                table: "reservations"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_reference",
                schema: "venue",
                table: "reservations"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_status",
                schema: "venue",
                table: "reservations"
            );

            migrationBuilder.DropColumn(
                name: "settlement_mode",
                schema: "venue",
                table: "reservations"
            );
        }
    }
}
