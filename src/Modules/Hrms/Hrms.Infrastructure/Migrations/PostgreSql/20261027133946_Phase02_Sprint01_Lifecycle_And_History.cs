using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase02_Sprint01_Lifecycle_And_History : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "end_date",
                schema: "hrms",
                table: "staff_members",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "probation_end_date",
                schema: "hrms",
                table: "staff_members",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "probation_notes",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "probation_outcome",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "probation_start_date",
                schema: "hrms",
                table: "staff_members",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "termination_notes",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "termination_reason",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "employment_lifecycle_changes",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    effective_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    previous_summary = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    new_summary = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    previous_home_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_home_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_primary_department_id = table.Column<Guid>(
                        type: "uuid",
                        nullable: true
                    ),
                    new_primary_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_direct_manager_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_direct_manager_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    new_end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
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
                    table.PrimaryKey("PK_employment_lifecycle_changes", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_staff_member_id",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_tenant_id",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_tenant_id_staff_member_id_effe~",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                columns: new[] { "tenant_id", "staff_member_id", "effective_date" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "employment_lifecycle_changes", schema: "hrms");

            migrationBuilder.DropColumn(name: "end_date", schema: "hrms", table: "staff_members");

            migrationBuilder.DropColumn(
                name: "probation_end_date",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "probation_notes",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "probation_outcome",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "probation_start_date",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "termination_notes",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "termination_reason",
                schema: "hrms",
                table: "staff_members"
            );
        }
    }
}
