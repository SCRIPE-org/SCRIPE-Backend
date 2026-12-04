using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase04_Sprint01_LeaveTypes_Holidays_And_Balances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "leave_balance_movements",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    leave_balance_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_type = table.Column<int>(type: "integer", nullable: false),
                    amount_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    balance_after = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_leave_balance_movements", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "leave_balances",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    leave_year = table.Column<int>(type: "integer", nullable: false),
                    entitled_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    opening_balance_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    carried_over_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    adjusted_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    used_days = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    prior_service_years = table.Column<int>(type: "integer", nullable: false),
                    has_verified_disability = table.Column<bool>(type: "boolean", nullable: false),
                    is_hazardous_location = table.Column<bool>(type: "boolean", nullable: false),
                    company_policy_days_override = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: true
                    ),
                    entitlement_rule_applied = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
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
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_leave_balances", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "leave_types",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    category = table.Column<int>(type: "integer", nullable: false),
                    deducts_from_annual_balance = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    max_consecutive_days = table.Column<int>(type: "integer", nullable: true),
                    max_days_per_year = table.Column<int>(type: "integer", nullable: true),
                    requires_attachment = table.Column<bool>(type: "boolean", nullable: false),
                    is_paid = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_leave_types", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "public_holidays",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_public_holidays", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_leave_balance_id",
                schema: "hrms",
                table: "leave_balance_movements",
                column: "leave_balance_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id",
                schema: "hrms",
                table: "leave_balance_movements",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_staff_member_id",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "staff_member_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balances_tenant_id",
                schema: "hrms",
                table: "leave_balances",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balances_tenant_id_staff_member_id_leave_year",
                schema: "hrms",
                table: "leave_balances",
                columns: new[] { "tenant_id", "staff_member_id", "leave_year" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_tenant_id",
                schema: "hrms",
                table: "leave_types",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_tenant_id_code",
                schema: "hrms",
                table: "leave_types",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_public_holidays_tenant_id",
                schema: "hrms",
                table: "public_holidays",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_public_holidays_tenant_id_date_branch_id",
                schema: "hrms",
                table: "public_holidays",
                columns: new[] { "tenant_id", "date", "branch_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "leave_balance_movements", schema: "hrms");

            migrationBuilder.DropTable(name: "leave_balances", schema: "hrms");

            migrationBuilder.DropTable(name: "leave_types", schema: "hrms");

            migrationBuilder.DropTable(name: "public_holidays", schema: "hrms");
        }
    }
}
