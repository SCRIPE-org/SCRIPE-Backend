using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddForemanMusterOvertimePolicyAndEndOfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "subcontract_reference",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subcontractor_name",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "muster_batch_ref",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subcontractor_name",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "overtime_category",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "overtime_multiplier",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "end_of_service_settlements",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    settlement_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hire_date = table.Column<DateOnly>(type: "date", nullable: false),
                    termination_date = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<int>(type: "integer", nullable: false),
                    service_years = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    last_monthly_salary = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    gratuity_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    unused_leave_days = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    leave_encashment_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    unpaid_wages_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    outstanding_advance_deduction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    unapplied_penalty_deduction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    other_adjustments = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    net_settlement_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    outstanding_custody_count = table.Column<int>(type: "integer", nullable: false),
                    custody_cleared = table.Column<bool>(type: "boolean", nullable: false),
                    finance_cleared = table.Column<bool>(type: "boolean", nullable: false),
                    hr_cleared = table.Column<bool>(type: "boolean", nullable: false),
                    site_manager_cleared = table.Column<bool>(type: "boolean", nullable: false),
                    clearance_override_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    approved_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finalized_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    calculation_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    legal_disclaimer = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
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
                    table.PrimaryKey("PK_end_of_service_settlements", x => x.id);
                    table.ForeignKey(
                        name: "FK_end_of_service_settlements_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_staff_member_id",
                schema: "hrms",
                table: "end_of_service_settlements",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_tenant_id",
                schema: "hrms",
                table: "end_of_service_settlements",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_tenant_id_settlement_number",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "tenant_id", "settlement_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_tenant_id_staff_member_id",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_tenant_id_status",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "tenant_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "end_of_service_settlements",
                schema: "hrms");

            migrationBuilder.DropColumn(
                name: "subcontract_reference",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "subcontractor_name",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "muster_batch_ref",
                schema: "hrms",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "subcontractor_name",
                schema: "hrms",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "overtime_category",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "overtime_multiplier",
                schema: "hrms",
                table: "attendance_records");
        }
    }
}
