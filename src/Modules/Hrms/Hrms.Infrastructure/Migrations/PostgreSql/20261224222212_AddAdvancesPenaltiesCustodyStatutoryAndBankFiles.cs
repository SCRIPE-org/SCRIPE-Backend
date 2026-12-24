using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddAdvancesPenaltiesCustodyStatutoryAndBankFiles : Migration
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
                name: "payroll_bank_payment_items",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_advances",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_batches",
                schema: "hrms");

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
        }
    }
}
