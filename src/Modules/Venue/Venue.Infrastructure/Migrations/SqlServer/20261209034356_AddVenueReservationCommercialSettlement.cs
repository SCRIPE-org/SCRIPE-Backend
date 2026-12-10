using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddVenueReservationCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalSettlementConfirmedAtUtc",
                schema: "venue",
                table: "Reservations",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ExternalSettlementConfirmedByActorId",
                schema: "venue",
                table: "Reservations",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ExternalSettlementReference",
                schema: "venue",
                table: "Reservations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "ExternalSettlementStatus",
                schema: "venue",
                table: "Reservations",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "SettlementMode",
                schema: "venue",
                table: "Reservations",
                type: "int",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExternalSettlementConfirmedAtUtc",
                schema: "venue",
                table: "Reservations"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementConfirmedByActorId",
                schema: "venue",
                table: "Reservations"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementReference",
                schema: "venue",
                table: "Reservations"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementStatus",
                schema: "venue",
                table: "Reservations"
            );

            migrationBuilder.DropColumn(
                name: "SettlementMode",
                schema: "venue",
                table: "Reservations"
            );
        }
    }
}
