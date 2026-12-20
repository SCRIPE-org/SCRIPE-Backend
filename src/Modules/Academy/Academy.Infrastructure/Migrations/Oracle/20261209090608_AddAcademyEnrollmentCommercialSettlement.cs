using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAcademyEnrollmentCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EXTERNAL_SETTLEMENT_CONFIRMED_AT_UTC",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "EXTERNAL_SETTLEMENT_CONFIRMED_BY_ACTOR_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "EXTERNAL_SETTLEMENT_REFERENCE",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "EXTERNAL_SETTLEMENT_STATUS",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "SETTLEMENT_MODE",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EXTERNAL_SETTLEMENT_CONFIRMED_AT_UTC",
                schema: "ACADEMY",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "EXTERNAL_SETTLEMENT_CONFIRMED_BY_ACTOR_ID",
                schema: "ACADEMY",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "EXTERNAL_SETTLEMENT_REFERENCE",
                schema: "ACADEMY",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "EXTERNAL_SETTLEMENT_STATUS",
                schema: "ACADEMY",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "SETTLEMENT_MODE",
                schema: "ACADEMY",
                table: "Enrollments"
            );
        }
    }
}
