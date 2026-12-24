using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddContractingProjectsSitesGpsAndDailyWages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_subject_to_social_insurance",
                schema: "hrms",
                table: "staff_members",
                type: "boolean",
                nullable: false,
                defaultValue: true);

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

            migrationBuilder.AddColumn<Guid>(
                name: "project_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true);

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
                name: "project_labour_cost_lines",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_staff_assignments",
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
                name: "is_subject_to_social_insurance",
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
                name: "project_id",
                schema: "hrms",
                table: "attendance_records");
        }
    }
}
