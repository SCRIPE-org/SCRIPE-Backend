using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddAcademyEnrollmentCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "external_settlement_confirmed_at_utc",
                schema: "academy",
                table: "Enrollments",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "external_settlement_confirmed_by_actor_id",
                schema: "academy",
                table: "Enrollments",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "external_settlement_reference",
                schema: "academy",
                table: "Enrollments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "external_settlement_status",
                schema: "academy",
                table: "Enrollments",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "settlement_mode",
                schema: "academy",
                table: "Enrollments",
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
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_confirmed_by_actor_id",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_reference",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "external_settlement_status",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "settlement_mode",
                schema: "academy",
                table: "Enrollments"
            );
        }
    }
}
