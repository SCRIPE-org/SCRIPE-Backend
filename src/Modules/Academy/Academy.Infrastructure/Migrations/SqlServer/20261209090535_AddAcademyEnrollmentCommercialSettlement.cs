using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAcademyEnrollmentCommercialSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExternalSettlementConfirmedAtUtc",
                schema: "academy",
                table: "Enrollments",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ExternalSettlementConfirmedByActorId",
                schema: "academy",
                table: "Enrollments",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ExternalSettlementReference",
                schema: "academy",
                table: "Enrollments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "ExternalSettlementStatus",
                schema: "academy",
                table: "Enrollments",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<int>(
                name: "SettlementMode",
                schema: "academy",
                table: "Enrollments",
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
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementConfirmedByActorId",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementReference",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "ExternalSettlementStatus",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.DropColumn(
                name: "SettlementMode",
                schema: "academy",
                table: "Enrollments"
            );
        }
    }
}
