using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddContractingOperationsOvertimeAndEndOfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bank_account_holder_name",
                schema: "hrms",
                table: "staff_personal_records",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bank_branch_code",
                schema: "hrms",
                table: "staff_personal_records",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payment_channel",
                schema: "hrms",
                table: "staff_personal_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_subject_to_social_insurance",
                schema: "hrms",
                table: "staff_members",
                type: "boolean",
                nullable: false,
                defaultValue: true);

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
                name: "trade_specialty",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "worker_category",
                schema: "hrms",
                table: "staff_members",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "annual_taxable_income",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "employee_social_insurance_amount",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "employer_social_insurance_amount",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "income_tax_withholding_amount",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "insurable_wage",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "martyrs_fund_amount",
                schema: "hrms",
                table: "payroll_employee_results",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "check_in_accuracy_meters",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "check_in_distance_meters",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "check_in_geofence_status",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "check_in_latitude",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "check_in_longitude",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "check_out_accuracy_meters",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "check_out_distance_meters",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "check_out_geofence_status",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "check_out_latitude",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "check_out_longitude",
                schema: "hrms",
                table: "attendance_records",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "construction_site_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "device_info",
                schema: "hrms",
                table: "attendance_records",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "geofence_override_reason",
                schema: "hrms",
                table: "attendance_records",
                type: "character varying(500)",
                maxLength: 500,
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

            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "employee_advances",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    advance_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    principal_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    installment_count = table.Column<int>(type: "integer", nullable: false),
                    installment_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    repaid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    remaining_balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    first_deduction_year = table.Column<int>(type: "integer", nullable: false),
                    first_deduction_month = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    approved_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    disbursed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    disbursement_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    disbursement_method = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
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
                    table.PrimaryKey("PK_employee_advances", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_advances_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_penalties",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    penalty_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_date = table.Column<DateOnly>(type: "date", nullable: false),
                    penalty_type = table.Column<int>(type: "integer", nullable: false),
                    days_deducted = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    policy_reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    apply_year = table.Column<int>(type: "integer", nullable: false),
                    apply_month = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    approved_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_employee_penalties", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_penalties_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_penalties_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateTable(
                name: "hrms_projects",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    client_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    contract_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    project_manager_staff_id = table.Column<Guid>(type: "uuid", nullable: true),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    planned_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    actual_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    budget_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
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
                    table.PrimaryKey("PK_hrms_projects", x => x.id);
                    table.ForeignKey(
                        name: "FK_hrms_projects_staff_members_project_manager_staff_id",
                        column: x => x.project_manager_staff_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "payroll_bank_payment_batches",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    format = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    total_employees_count = table.Column<int>(type: "integer", nullable: false),
                    eligible_count = table.Column<int>(type: "integer", nullable: false),
                    excluded_count = table.Column<int>(type: "integer", nullable: false),
                    total_net_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    generated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    generated_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    download_count = table.Column<int>(type: "integer", nullable: false),
                    last_downloaded_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    void_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_batches", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_payroll_periods_payroll_period~",
                        column: x => x.payroll_period_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_periods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_batches",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    total_payroll_cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_allocated_cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_unallocated_cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    generated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    generated_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    finalized_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finalized_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_project_labour_cost_batches", x => x.id);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_payroll_periods_payroll_period_~",
                        column: x => x.payroll_period_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_periods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_advance_repayments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    employee_advance_id = table.Column<Guid>(type: "uuid", nullable: false),
                    installment_number = table.Column<int>(type: "integer", nullable: false),
                    due_year = table.Column<int>(type: "integer", nullable: false),
                    due_month = table.Column<int>(type: "integer", nullable: false),
                    scheduled_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    paid_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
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
                    table.PrimaryKey("PK_employee_advance_repayments", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_employee_advances_employee_adva~",
                        column: x => x.employee_advance_id,
                        principalSchema: "hrms",
                        principalTable: "employee_advances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "construction_sites",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    organization_site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    site_supervisor_staff_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    geofence_radius_meters = table.Column<int>(type: "integer", nullable: false),
                    require_geofence_check = table.Column<bool>(type: "boolean", nullable: false),
                    time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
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
                    table.PrimaryKey("PK_construction_sites", x => x.id);
                    table.ForeignKey(
                        name: "FK_construction_sites_hrms_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_construction_sites_staff_members_site_supervisor_staff_id",
                        column: x => x.site_supervisor_staff_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "payroll_bank_payment_items",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    employee_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    payment_channel = table.Column<int>(type: "integer", nullable: false),
                    bank_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    bank_branch_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    masked_account_number = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    masked_iban = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    account_holder_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    net_payable_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    validation_status = table.Column<int>(type: "integer", nullable: false),
                    validation_message = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_payroll_bank_payment_batches_bat~",
                        column: x => x.batch_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_bank_payment_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_wage_attendance_entries",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: true),
                    construction_site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    work_date = table.Column<DateOnly>(type: "date", nullable: false),
                    attendance_record_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payable_units = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    daily_rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    overtime_units = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    overtime_rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    subcontractor_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    muster_batch_ref = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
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
                    table.PrimaryKey("PK_daily_wage_attendance_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_attendance_records_attendance~",
                        column: x => x.attendance_record_id,
                        principalSchema: "hrms",
                        principalTable: "attendance_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_construction_sites_constructi~",
                        column: x => x.construction_site_id,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_hrms_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_custody",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    custody_number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: true),
                    construction_site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    asset_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    asset_code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    serial_number = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    estimated_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    issued_date = table.Column<DateOnly>(type: "date", nullable: false),
                    expected_return_date = table.Column<DateOnly>(type: "date", nullable: true),
                    condition_at_issue = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    returned_date = table.Column<DateOnly>(type: "date", nullable: true),
                    condition_at_return = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    return_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_employee_custody", x => x.id);
                    table.ForeignKey(
                        name: "FK_employee_custody_construction_sites_construction_site_id",
                        column: x => x.construction_site_id,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_custody_hrms_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_custody_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_lines",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payroll_employee_result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: true),
                    construction_site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    allocation_basis = table.Column<int>(type: "integer", nullable: false),
                    allocation_ratio = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    work_days_or_units = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    gross_wage_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    employer_social_insurance_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_allocated_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_project_labour_cost_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_construction_sites_construction_s~",
                        column: x => x.construction_site_id,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_hrms_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_payroll_employee_results_payroll_~",
                        column: x => x.payroll_employee_result_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_employee_results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_project_labour_cost_batches_batch~",
                        column: x => x.batch_id,
                        principalSchema: "hrms",
                        principalTable: "project_labour_cost_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_staff_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    construction_site_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_on_project = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    allocation_percentage = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_project_staff_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_construction_sites_construction_s~",
                        column: x => x.construction_site_id,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_hrms_projects_project_id",
                        column: x => x.project_id,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_construction_site_id",
                schema: "hrms",
                table: "attendance_records",
                column: "construction_site_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_project_id",
                schema: "hrms",
                table: "attendance_records",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_construction_site_id",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "construction_site_id" });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_project_id",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "project_id" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_project_id",
                schema: "hrms",
                table: "construction_sites",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_site_supervisor_staff_id",
                schema: "hrms",
                table: "construction_sites",
                column: "site_supervisor_staff_id");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_tenant_id",
                schema: "hrms",
                table: "construction_sites",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_tenant_id_code",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_tenant_id_project_id",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "tenant_id", "project_id" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_tenant_id_status",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_attendance_record_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "attendance_record_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_construction_site_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "construction_site_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_payroll_run_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_project_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_staff_member_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_tenant_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_tenant_id_payroll_run_id",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "tenant_id", "payroll_run_id" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_tenant_id_staff_member_id_wor~",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "tenant_id", "staff_member_id", "work_date", "project_id" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_tenant_id_status",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_employee_advance_id",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "employee_advance_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_payroll_run_id",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_tenant_id",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_tenant_id_due_year_due_month_st~",
                schema: "hrms",
                table: "employee_advance_repayments",
                columns: new[] { "tenant_id", "due_year", "due_month", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_tenant_id_employee_advance_id_i~",
                schema: "hrms",
                table: "employee_advance_repayments",
                columns: new[] { "tenant_id", "employee_advance_id", "installment_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_staff_member_id",
                schema: "hrms",
                table: "employee_advances",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_tenant_id",
                schema: "hrms",
                table: "employee_advances",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_tenant_id_advance_number",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "tenant_id", "advance_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_tenant_id_staff_member_id",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_tenant_id_status",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_construction_site_id",
                schema: "hrms",
                table: "employee_custody",
                column: "construction_site_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_project_id",
                schema: "hrms",
                table: "employee_custody",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_staff_member_id",
                schema: "hrms",
                table: "employee_custody",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_tenant_id",
                schema: "hrms",
                table: "employee_custody",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_tenant_id_custody_number",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "tenant_id", "custody_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_tenant_id_staff_member_id",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_tenant_id_status",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_payroll_run_id",
                schema: "hrms",
                table: "employee_penalties",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_staff_member_id",
                schema: "hrms",
                table: "employee_penalties",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_tenant_id",
                schema: "hrms",
                table: "employee_penalties",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_tenant_id_apply_year_apply_month_status",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "tenant_id", "apply_year", "apply_month", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_tenant_id_penalty_number",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "tenant_id", "penalty_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_tenant_id_staff_member_id",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "tenant_id", "staff_member_id" });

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

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_branch_id",
                schema: "hrms",
                table: "hrms_projects",
                column: "branch_id");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_project_manager_staff_id",
                schema: "hrms",
                table: "hrms_projects",
                column: "project_manager_staff_id");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_tenant_id",
                schema: "hrms",
                table: "hrms_projects",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_tenant_id_code",
                schema: "hrms",
                table: "hrms_projects",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_tenant_id_status",
                schema: "hrms",
                table: "hrms_projects",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_payroll_period_id",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "payroll_period_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_payroll_run_id",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_tenant_id",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_tenant_id_batch_number",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                columns: new[] { "tenant_id", "batch_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_tenant_id_payroll_run_id",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                columns: new[] { "tenant_id", "payroll_run_id" },
                unique: true,
                filter: "\"status\" <> 3 AND \"is_deleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_batch_id",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_staff_member_id",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_tenant_id",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_tenant_id_batch_id",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                columns: new[] { "tenant_id", "batch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_payroll_period_id",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "payroll_period_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_payroll_run_id",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_tenant_id",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_tenant_id_payroll_period_id",
                schema: "hrms",
                table: "project_labour_cost_batches",
                columns: new[] { "tenant_id", "payroll_period_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_tenant_id_payroll_run_id",
                schema: "hrms",
                table: "project_labour_cost_batches",
                columns: new[] { "tenant_id", "payroll_run_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_batch_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_construction_site_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "construction_site_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_payroll_employee_result_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "payroll_employee_result_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_project_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_staff_member_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_tenant_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_tenant_id_batch_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "tenant_id", "batch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_tenant_id_project_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "tenant_id", "project_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_tenant_id_staff_member_id",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_construction_site_id",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "construction_site_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_project_id",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_staff_member_id",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_tenant_id",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_tenant_id_construction_site_id",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "tenant_id", "construction_site_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_tenant_id_project_id",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "tenant_id", "project_id" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_tenant_id_staff_member_id",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_attendance_records_construction_sites_construction_site_id",
                schema: "hrms",
                table: "attendance_records",
                column: "construction_site_id",
                principalSchema: "hrms",
                principalTable: "construction_sites",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_attendance_records_hrms_projects_project_id",
                schema: "hrms",
                table: "attendance_records",
                column: "project_id",
                principalSchema: "hrms",
                principalTable: "hrms_projects",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_attendance_records_construction_sites_construction_site_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropForeignKey(
                name: "FK_attendance_records_hrms_projects_project_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropTable(
                name: "daily_wage_attendance_entries",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_advance_repayments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_custody",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_penalties",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "end_of_service_settlements",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_items",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_labour_cost_lines",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_staff_assignments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_advances",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_batches",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_labour_cost_batches",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "construction_sites",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "hrms_projects",
                schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_attendance_records_construction_site_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropIndex(
                name: "IX_attendance_records_project_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropIndex(
                name: "IX_attendance_records_tenant_id_construction_site_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropIndex(
                name: "IX_attendance_records_tenant_id_project_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "bank_account_holder_name",
                schema: "hrms",
                table: "staff_personal_records");

            migrationBuilder.DropColumn(
                name: "bank_branch_code",
                schema: "hrms",
                table: "staff_personal_records");

            migrationBuilder.DropColumn(
                name: "payment_channel",
                schema: "hrms",
                table: "staff_personal_records");

            migrationBuilder.DropColumn(
                name: "is_subject_to_social_insurance",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "subcontract_reference",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "subcontractor_name",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "trade_specialty",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "worker_category",
                schema: "hrms",
                table: "staff_members");

            migrationBuilder.DropColumn(
                name: "annual_taxable_income",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "employee_social_insurance_amount",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "employer_social_insurance_amount",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "income_tax_withholding_amount",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "insurable_wage",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "martyrs_fund_amount",
                schema: "hrms",
                table: "payroll_employee_results");

            migrationBuilder.DropColumn(
                name: "check_in_accuracy_meters",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_in_distance_meters",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_in_geofence_status",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_in_latitude",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_in_longitude",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_out_accuracy_meters",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_out_distance_meters",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_out_geofence_status",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_out_latitude",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "check_out_longitude",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "construction_site_id",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "device_info",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "geofence_override_reason",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "overtime_category",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "overtime_multiplier",
                schema: "hrms",
                table: "attendance_records");

            migrationBuilder.DropColumn(
                name: "project_id",
                schema: "hrms",
                table: "attendance_records");
        }
    }
}
