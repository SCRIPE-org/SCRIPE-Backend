using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase01_EmployeeCore_And_JobCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ADDITIONAL_DEPARTMENT_IDS",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "NVARCHAR2(2000)",
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DIRECT_MANAGER_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "EMPLOYEE_CODE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "HIRE_DATE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "HOME_BRANCH_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "JOB_DEFINITION_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "JOB_GRADE_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PHONE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PRIMARY_DEPARTMENT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "JOB_DEFINITIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JOB_DEFINITIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "JOB_GRADES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    LABEL = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JOB_GRADES", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_DIRECT_MANAGER_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "DIRECT_MANAGER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_HOME_BRANCH_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "HOME_BRANCH_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_PRIMARY_DEPARTMENT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "PRIMARY_DEPARTMENT_ID"
            );

            migrationBuilder.Sql(
                @"
                BEGIN
                    EXECUTE IMMEDIATE 'UPDATE ""HRMS"".""STAFF_MEMBERS"" SET ""EMPLOYEE_CODE"" = ''EMP-'' || UPPER(SUBSTR(RAWTOHEX(""ID""), 1, 8)) WHERE ""EMPLOYEE_CODE"" = '''' OR ""EMPLOYEE_CODE"" IS NULL';
                    EXECUTE IMMEDIATE 'UPDATE ""HRMS"".""STAFF_MEMBERS"" SET ""HIRE_DATE"" = ""CREATED_AT"" WHERE ""HIRE_DATE"" = TIMESTAMP ''0001-01-01 00:00:00'' OR ""HIRE_DATE"" IS NULL';
                EXCEPTION
                    WHEN OTHERS THEN NULL;
                END;
            "
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID_EMPLOYEE_CODE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                columns: new[] { "TENANT_ID", "EMPLOYEE_CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JOB_DEFINITIONS_TENANT_ID",
                schema: "HRMS",
                table: "JOB_DEFINITIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JOB_DEFINITIONS_TENANT_ID_CODE",
                schema: "HRMS",
                table: "JOB_DEFINITIONS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JOB_GRADES_TENANT_ID",
                schema: "HRMS",
                table: "JOB_GRADES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JOB_GRADES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "JOB_GRADES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "JOB_DEFINITIONS", schema: "HRMS");

            migrationBuilder.DropTable(name: "JOB_GRADES", schema: "HRMS");

            migrationBuilder.DropIndex(
                name: "IX_STAFF_MEMBERS_DIRECT_MANAGER_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropIndex(
                name: "IX_STAFF_MEMBERS_HOME_BRANCH_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropIndex(
                name: "IX_STAFF_MEMBERS_PRIMARY_DEPARTMENT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID_EMPLOYEE_CODE",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "ADDITIONAL_DEPARTMENT_IDS",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "DIRECT_MANAGER_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "EMPLOYEE_CODE",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(name: "HIRE_DATE", schema: "HRMS", table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "HOME_BRANCH_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "JOB_DEFINITION_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(
                name: "JOB_GRADE_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );

            migrationBuilder.DropColumn(name: "PHONE", schema: "HRMS", table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "PRIMARY_DEPARTMENT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS"
            );
        }
    }
}
