using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase06_Sprint01_PayrollFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "payroll_periods",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    year = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_periods", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "payroll_runs",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    run_date = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    total_gross_earnings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total_net_payable = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    total_employees_count = table.Column<int>(type: "integer", nullable: false),
                    needs_review_count = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_runs", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_runs_payroll_periods_payroll_period_id",
                        column: x => x.payroll_period_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_periods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payroll_employee_results",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    wage_basis = table.Column<int>(type: "integer", nullable: false),
                    base_rate = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    base_earnings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    recurring_allowances = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    one_off_earnings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    approved_overtime_earnings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    recorded_deductions = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    gross_earnings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    employee_statutory_withholdings = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    employer_statutory_contributions = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    net_payable = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    requires_review = table.Column<bool>(type: "boolean", nullable: false),
                    review_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_employee_results", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_employee_results_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_payroll_employee_results_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "payroll_line_items",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_employee_result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_type = table.Column<int>(type: "integer", nullable: false),
                    source_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    calculation_details = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_pending_review = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payroll_line_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_line_items_payroll_employee_results_payroll_employe~",
                        column: x => x.payroll_employee_result_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_employee_results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_payroll_run_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "payroll_run_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_staff_member_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_tenant_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_tenant_id_payroll_run_id_staff_mem~",
                schema: "hrms",
                table: "payroll_employee_results",
                columns: new[] { "tenant_id", "payroll_run_id", "staff_member_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_payroll_employee_result_id",
                schema: "hrms",
                table: "payroll_line_items",
                column: "payroll_employee_result_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_tenant_id",
                schema: "hrms",
                table: "payroll_line_items",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_tenant_id_payroll_employee_result_id_lin~",
                schema: "hrms",
                table: "payroll_line_items",
                columns: new[] { "tenant_id", "payroll_employee_result_id", "line_type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_periods_tenant_id",
                schema: "hrms",
                table: "payroll_periods",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_periods_tenant_id_year_month",
                schema: "hrms",
                table: "payroll_periods",
                columns: new[] { "tenant_id", "year", "month" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_payroll_period_id",
                schema: "hrms",
                table: "payroll_runs",
                column: "payroll_period_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id",
                schema: "hrms",
                table: "payroll_runs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id_run_number",
                schema: "hrms",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "run_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id_status",
                schema: "hrms",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "payroll_line_items", schema: "hrms");

            migrationBuilder.DropTable(name: "payroll_employee_results", schema: "hrms");

            migrationBuilder.DropTable(name: "payroll_runs", schema: "hrms");

            migrationBuilder.DropTable(name: "payroll_periods", schema: "hrms");
        }
    }
}
