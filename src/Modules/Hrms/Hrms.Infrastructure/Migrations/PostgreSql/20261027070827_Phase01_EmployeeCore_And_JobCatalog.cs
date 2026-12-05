using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase01_EmployeeCore_And_JobCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "additional_department_ids",
                schema: "hrms",
                table: "staff_members",
                type: "text",
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<Guid>(
                name: "direct_manager_id",
                schema: "hrms",
                table: "staff_members",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "employee_code",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "hire_date",
                schema: "hrms",
                table: "staff_members",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "home_branch_id",
                schema: "hrms",
                table: "staff_members",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "job_definition_id",
                schema: "hrms",
                table: "staff_members",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "job_grade_id",
                schema: "hrms",
                table: "staff_members",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "phone",
                schema: "hrms",
                table: "staff_members",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "primary_department_id",
                schema: "hrms",
                table: "staff_members",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "job_definitions",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    title = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_job_definitions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "job_grades",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    label = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_job_grades", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_direct_manager_id",
                schema: "hrms",
                table: "staff_members",
                column: "direct_manager_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_home_branch_id",
                schema: "hrms",
                table: "staff_members",
                column: "home_branch_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_primary_department_id",
                schema: "hrms",
                table: "staff_members",
                column: "primary_department_id"
            );

            migrationBuilder.Sql(
                @"
                UPDATE hrms.staff_members
                SET employee_code = 'EMP-' || UPPER(SUBSTRING(REPLACE(id::text, '-', ''), 1, 8))
                WHERE employee_code = '' OR employee_code IS NULL;
                UPDATE hrms.staff_members
                SET hire_date = created_at
                WHERE hire_date = '0001-01-01 00:00:00+00'::timestamptz OR hire_date IS NULL;
            "
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_tenant_id_employee_code",
                schema: "hrms",
                table: "staff_members",
                columns: new[] { "tenant_id", "employee_code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_job_definitions_tenant_id",
                schema: "hrms",
                table: "job_definitions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_job_definitions_tenant_id_code",
                schema: "hrms",
                table: "job_definitions",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_job_grades_tenant_id",
                schema: "hrms",
                table: "job_grades",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_job_grades_tenant_id_code",
                schema: "hrms",
                table: "job_grades",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "job_definitions", schema: "hrms");

            migrationBuilder.DropTable(name: "job_grades", schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_staff_members_direct_manager_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropIndex(
                name: "IX_staff_members_home_branch_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropIndex(
                name: "IX_staff_members_primary_department_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropIndex(
                name: "IX_staff_members_tenant_id_employee_code",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "additional_department_ids",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "direct_manager_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "employee_code",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(name: "hire_date", schema: "hrms", table: "staff_members");

            migrationBuilder.DropColumn(
                name: "home_branch_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "job_definition_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(
                name: "job_grade_id",
                schema: "hrms",
                table: "staff_members"
            );

            migrationBuilder.DropColumn(name: "phone", schema: "hrms", table: "staff_members");

            migrationBuilder.DropColumn(
                name: "primary_department_id",
                schema: "hrms",
                table: "staff_members"
            );
        }
    }
}
