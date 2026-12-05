using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPayrollFinalizationAndPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinalizedAtUtc",
                schema: "hrms",
                table: "PayrollRuns",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "FinalizedBy",
                schema: "hrms",
                table: "PayrollRuns",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                schema: "hrms",
                table: "PayrollRuns",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                schema: "hrms",
                table: "PayrollRuns",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PaymentReportedAtUtc",
                schema: "hrms",
                table: "PayrollRuns",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PaymentReportedBy",
                schema: "hrms",
                table: "PayrollRuns",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "PaymentStatus",
                schema: "hrms",
                table: "PayrollRuns",
                type: "int",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FinalizedAtUtc",
                schema: "hrms",
                table: "PayrollRuns"
            );

            migrationBuilder.DropColumn(name: "FinalizedBy", schema: "hrms", table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                schema: "hrms",
                table: "PayrollRuns"
            );

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                schema: "hrms",
                table: "PayrollRuns"
            );

            migrationBuilder.DropColumn(
                name: "PaymentReportedAtUtc",
                schema: "hrms",
                table: "PayrollRuns"
            );

            migrationBuilder.DropColumn(
                name: "PaymentReportedBy",
                schema: "hrms",
                table: "PayrollRuns"
            );

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                schema: "hrms",
                table: "PayrollRuns"
            );
        }
    }
}
