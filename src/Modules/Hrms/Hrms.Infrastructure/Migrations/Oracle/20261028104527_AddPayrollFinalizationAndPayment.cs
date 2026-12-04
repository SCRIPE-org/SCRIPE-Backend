using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPayrollFinalizationAndPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FINALIZED_AT_UTC",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "FINALIZED_BY",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PAYMENT_METHOD",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PAYMENT_REFERENCE",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PAYMENT_REPORTED_AT_UTC",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PAYMENT_REPORTED_BY",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "PAYMENT_STATUS",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FINALIZED_AT_UTC",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "FINALIZED_BY",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "PAYMENT_METHOD",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "PAYMENT_REFERENCE",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "PAYMENT_REPORTED_AT_UTC",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "PAYMENT_REPORTED_BY",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );

            migrationBuilder.DropColumn(
                name: "PAYMENT_STATUS",
                schema: "HRMS",
                table: "PAYROLL_RUNS"
            );
        }
    }
}
