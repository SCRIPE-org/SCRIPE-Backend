using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase02_Sprint01_Lifecycle_And_History : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "END_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PROBATION_END_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PROBATION_NOTES",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PROBATION_OUTCOME",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PROBATION_START_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TERMINATION_NOTES",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TERMINATION_REASON",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_LIFECYCLE_CHANGES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGE_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    EFFECTIVE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    PREVIOUS_SUMMARY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    NEW_SUMMARY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PREVIOUS_HOME_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_HOME_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_PRIMARY_DEPARTMENT_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    NEW_PRIMARY_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_JOB_DEFINITION_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    NEW_JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_DIRECT_MANAGER_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    NEW_DIRECT_MANAGER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    NEW_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EMPLOYMENT_LIFECYCLE_CHANGES", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_DATE",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_DATE" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EMPLOYMENT_LIFECYCLE_CHANGES", schema: "HRMS");

            migrationBuilder.DropColumn(name: "END_DATE", schema: "HRMS", table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "PROBATION_END_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "PROBATION_NOTES",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "PROBATION_OUTCOME",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "PROBATION_START_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "TERMINATION_NOTES",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "TERMINATION_REASON",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );
        }
    }
}
