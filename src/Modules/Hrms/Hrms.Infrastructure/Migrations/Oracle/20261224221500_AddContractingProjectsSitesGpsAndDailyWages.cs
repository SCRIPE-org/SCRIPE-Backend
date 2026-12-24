using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddContractingProjectsSitesGpsAndDailyWages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IS_SUBJECT_TO_SOCIAL_INSURANCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "TRADE_SPECIALTY",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WORKER_CATEGORY",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ANNUAL_TAXABLE_INCOME",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EMPLOYEE_SOCIAL_INSURANCE_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EMPLOYER_SOCIAL_INSURANCE_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "INCOME_TAX_WITHHOLDING_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "INSURABLE_WAGE",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MARTYRS_FUND_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_IN_ACCURACY_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_IN_DISTANCE_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CHECK_IN_GEOFENCE_STATUS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_IN_LATITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_IN_LONGITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_OUT_ACCURACY_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_OUT_DISTANCE_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CHECK_OUT_GEOFENCE_STATUS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_OUT_LATITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CHECK_OUT_LONGITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEVICE_INFO",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "VARCHAR2(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GEOFENCE_OVERRIDE_REASON",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "hrms_projects",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CLIENT_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CONTRACT_REFERENCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROJECT_MANAGER_STAFF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    PLANNED_END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    ACTUAL_END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    BUDGET_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hrms_projects", x => x.ID);
                    table.ForeignKey(
                        name: "FK_hrms_projects_STAFF_MEMBERS_PROJECT_MANAGER_STAFF_ID",
                        column: x => x.PROJECT_MANAGER_STAFF_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_batches",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYROLL_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_PAYROLL_COST = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_ALLOCATED_COST = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_UNALLOCATED_COST = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    GENERATED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    GENERATED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    FINALIZED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    FINALIZED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_labour_cost_batches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_PAYROLL_PERIODS_PAYROLL_PERIOD_ID",
                        column: x => x.PAYROLL_PERIOD_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_PERIODS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "construction_sites",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ADDRESS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CITY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ORGANIZATION_SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_SUPERVISOR_STAFF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LATITUDE = table.Column<decimal>(type: "DECIMAL(9,6)", precision: 9, scale: 6, nullable: true),
                    LONGITUDE = table.Column<decimal>(type: "DECIMAL(9,6)", precision: 9, scale: 6, nullable: true),
                    GEOFENCE_RADIUS_METERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUIRE_GEOFENCE_CHECK = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TIME_ZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_construction_sites", x => x.ID);
                    table.ForeignKey(
                        name: "FK_construction_sites_STAFF_MEMBERS_SITE_SUPERVISOR_STAFF_ID",
                        column: x => x.SITE_SUPERVISOR_STAFF_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_construction_sites_hrms_projects_PROJECT_ID",
                        column: x => x.PROJECT_ID,
                        principalSchema: "HRMS",
                        principalTable: "hrms_projects",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_wage_attendance_entries",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONSTRUCTION_SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORK_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    ATTENDANCE_RECORD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYABLE_UNITS = table.Column<decimal>(type: "DECIMAL(6,2)", precision: 6, scale: 2, nullable: false),
                    DAILY_RATE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    OVERTIME_UNITS = table.Column<decimal>(type: "DECIMAL(6,2)", precision: 6, scale: 2, nullable: false),
                    OVERTIME_RATE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPROVED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    APPROVED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    REJECTION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_wage_attendance_entries", x => x.ID);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_ATTENDANCE_RECORDS_ATTENDANCE_RECORD_ID",
                        column: x => x.ATTENDANCE_RECORD_ID,
                        principalSchema: "HRMS",
                        principalTable: "ATTENDANCE_RECORDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_construction_sites_CONSTRUCTION_SITE_ID",
                        column: x => x.CONSTRUCTION_SITE_ID,
                        principalSchema: "HRMS",
                        principalTable: "construction_sites",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_hrms_projects_PROJECT_ID",
                        column: x => x.PROJECT_ID,
                        principalSchema: "HRMS",
                        principalTable: "hrms_projects",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_lines",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BATCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYROLL_EMPLOYEE_RESULT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONSTRUCTION_SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOCATION_BASIS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ALLOCATION_RATIO = table.Column<decimal>(type: "DECIMAL(9,6)", precision: 9, scale: 6, nullable: false),
                    WORK_DAYS_OR_UNITS = table.Column<decimal>(type: "DECIMAL(10,2)", precision: 10, scale: 2, nullable: false),
                    GROSS_WAGE_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    EMPLOYER_SOCIAL_INSURANCE_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_ALLOCATED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_labour_cost_lines", x => x.ID);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_EMPLOYEE_RESULT_ID",
                        column: x => x.PAYROLL_EMPLOYEE_RESULT_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_EMPLOYEE_RESULTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_construction_sites_CONSTRUCTION_SITE_ID",
                        column: x => x.CONSTRUCTION_SITE_ID,
                        principalSchema: "HRMS",
                        principalTable: "construction_sites",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_hrms_projects_PROJECT_ID",
                        column: x => x.PROJECT_ID,
                        principalSchema: "HRMS",
                        principalTable: "hrms_projects",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_project_labour_cost_batches_BATCH_ID",
                        column: x => x.BATCH_ID,
                        principalSchema: "HRMS",
                        principalTable: "project_labour_cost_batches",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_staff_assignments",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONSTRUCTION_SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_ON_PROJECT = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    ALLOCATION_PERCENTAGE = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    EFFECTIVE_FROM = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_TO = table.Column<DateTime>(type: "DATE", nullable: true),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_staff_assignments", x => x.ID);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_construction_sites_CONSTRUCTION_SITE_ID",
                        column: x => x.CONSTRUCTION_SITE_ID,
                        principalSchema: "HRMS",
                        principalTable: "construction_sites",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_hrms_projects_PROJECT_ID",
                        column: x => x.PROJECT_ID,
                        principalSchema: "HRMS",
                        principalTable: "hrms_projects",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "CONSTRUCTION_SITE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "CONSTRUCTION_SITE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "PROJECT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_PROJECT_ID",
                schema: "HRMS",
                table: "construction_sites",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_SITE_SUPERVISOR_STAFF_ID",
                schema: "HRMS",
                table: "construction_sites",
                column: "SITE_SUPERVISOR_STAFF_ID");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TENANT_ID",
                schema: "HRMS",
                table: "construction_sites",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TENANT_ID_CODE",
                schema: "HRMS",
                table: "construction_sites",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TENANT_ID_PROJECT_ID",
                schema: "HRMS",
                table: "construction_sites",
                columns: new[] { "TENANT_ID", "PROJECT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "construction_sites",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_ATTENDANCE_RECORD_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "ATTENDANCE_RECORD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "CONSTRUCTION_SITE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_PROJECT_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TENANT_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TENANT_ID_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TENANT_ID", "PAYROLL_RUN_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TENANT_ID_STAFF_MEMBER_ID_WORK_DATE_PROJECT_ID",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "WORK_DATE", "PROJECT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_BRANCH_ID",
                schema: "HRMS",
                table: "hrms_projects",
                column: "BRANCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_PROJECT_MANAGER_STAFF_ID",
                schema: "HRMS",
                table: "hrms_projects",
                column: "PROJECT_MANAGER_STAFF_ID");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TENANT_ID",
                schema: "HRMS",
                table: "hrms_projects",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TENANT_ID_CODE",
                schema: "HRMS",
                table: "hrms_projects",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "hrms_projects",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_PAYROLL_PERIOD_ID",
                schema: "HRMS",
                table: "project_labour_cost_batches",
                column: "PAYROLL_PERIOD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "project_labour_cost_batches",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TENANT_ID",
                schema: "HRMS",
                table: "project_labour_cost_batches",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TENANT_ID_PAYROLL_PERIOD_ID",
                schema: "HRMS",
                table: "project_labour_cost_batches",
                columns: new[] { "TENANT_ID", "PAYROLL_PERIOD_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TENANT_ID_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "project_labour_cost_batches",
                columns: new[] { "TENANT_ID", "PAYROLL_RUN_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_BATCH_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "BATCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "CONSTRUCTION_SITE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_PAYROLL_EMPLOYEE_RESULT_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "PAYROLL_EMPLOYEE_RESULT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_PROJECT_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TENANT_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TENANT_ID_BATCH_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                columns: new[] { "TENANT_ID", "BATCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TENANT_ID_PROJECT_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                columns: new[] { "TENANT_ID", "PROJECT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "project_labour_cost_lines",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                column: "CONSTRUCTION_SITE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_PROJECT_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TENANT_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TENANT_ID_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                columns: new[] { "TENANT_ID", "CONSTRUCTION_SITE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TENANT_ID_PROJECT_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                columns: new[] { "TENANT_ID", "PROJECT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "project_staff_assignments",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.AddForeignKey(
                name: "FK_ATTENDANCE_RECORDS_construction_sites_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "CONSTRUCTION_SITE_ID",
                principalSchema: "HRMS",
                principalTable: "construction_sites",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ATTENDANCE_RECORDS_hrms_projects_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "PROJECT_ID",
                principalSchema: "HRMS",
                principalTable: "hrms_projects",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ATTENDANCE_RECORDS_construction_sites_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropForeignKey(
                name: "FK_ATTENDANCE_RECORDS_hrms_projects_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropTable(
                name: "daily_wage_attendance_entries",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "project_labour_cost_lines",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "project_staff_assignments",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "project_labour_cost_batches",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "construction_sites",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "hrms_projects",
                schema: "HRMS");

            migrationBuilder.DropIndex(
                name: "IX_ATTENDANCE_RECORDS_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropIndex(
                name: "IX_ATTENDANCE_RECORDS_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "IS_SUBJECT_TO_SOCIAL_INSURANCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "TRADE_SPECIALTY",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "WORKER_CATEGORY",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "ANNUAL_TAXABLE_INCOME",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "EMPLOYEE_SOCIAL_INSURANCE_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "EMPLOYER_SOCIAL_INSURANCE_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "INCOME_TAX_WITHHOLDING_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "INSURABLE_WAGE",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "MARTYRS_FUND_AMOUNT",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS");

            migrationBuilder.DropColumn(
                name: "CHECK_IN_ACCURACY_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_IN_DISTANCE_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_IN_GEOFENCE_STATUS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_IN_LATITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_IN_LONGITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_OUT_ACCURACY_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_OUT_DISTANCE_METERS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_OUT_GEOFENCE_STATUS",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_OUT_LATITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CHECK_OUT_LONGITUDE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "DEVICE_INFO",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "GEOFENCE_OVERRIDE_REASON",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");
        }
    }
}
