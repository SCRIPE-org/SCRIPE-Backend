using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPayrollFinalizationAndPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "finalized_at_utc",
                schema: "hrms",
                table: "payroll_runs",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "finalized_by",
                schema: "hrms",
                table: "payroll_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "payment_method",
                schema: "hrms",
                table: "payroll_runs",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "payment_reference",
                schema: "hrms",
                table: "payroll_runs",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "payment_reported_at_utc",
                schema: "hrms",
                table: "payroll_runs",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "payment_reported_by",
                schema: "hrms",
                table: "payroll_runs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "payment_status",
                schema: "hrms",
                table: "payroll_runs",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "finalized_at_utc",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "finalized_by",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "payment_method",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "payment_reference",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "payment_reported_at_utc",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "payment_reported_by",
                schema: "hrms",
                table: "payroll_runs"
            );

            migrationBuilder.DropColumn(
                name: "payment_status",
                schema: "hrms",
                table: "payroll_runs"
            );
        }
    }
}
