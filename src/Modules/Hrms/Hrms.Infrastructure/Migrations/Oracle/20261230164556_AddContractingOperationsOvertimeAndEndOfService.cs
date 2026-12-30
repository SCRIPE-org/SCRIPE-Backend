using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddContractingOperationsOvertimeAndEndOfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BANK_ACCOUNT_HOLDER_NAME",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BANK_BRANCH_CODE",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                type: "VARCHAR2(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PAYMENT_CHANNEL",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IS_SUBJECT_TO_SOCIAL_INSURANCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "SUBCONTRACTOR_NAME",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SUBCONTRACT_REFERENCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(80)",
                maxLength: 80,
                nullable: true);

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

            migrationBuilder.AddColumn<int>(
                name: "OVERTIME_CATEGORY",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OVERTIME_MULTIPLIER",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "DECIMAL(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "employee_advances",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADVANCE_NUMBER = table.Column<string>(type: "VARCHAR2(40)", maxLength: 40, nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRINCIPAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    INSTALLMENT_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    INSTALLMENT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    REPAID_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    REMAINING_BALANCE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    FIRST_DEDUCTION_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FIRST_DEDUCTION_MONTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPROVED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    APPROVED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    REJECTION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISBURSED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DISBURSEMENT_REFERENCE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    DISBURSEMENT_METHOD = table.Column<string>(type: "VARCHAR2(60)", maxLength: 60, nullable: true),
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
                    table.PrimaryKey("PK_employee_advances", x => x.ID);
                    table.ForeignKey(
                        name: "FK_employee_advances_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_penalties",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PENALTY_NUMBER = table.Column<string>(type: "VARCHAR2(40)", maxLength: 40, nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INCIDENT_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    PENALTY_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DAYS_DEDUCTED = table.Column<decimal>(type: "DECIMAL(6,2)", precision: 6, scale: 2, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    POLICY_REFERENCE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    APPLY_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPLY_MONTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPROVED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    APPROVED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    REJECTION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_employee_penalties", x => x.ID);
                    table.ForeignKey(
                        name: "FK_employee_penalties_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_penalties_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "end_of_service_settlements",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SETTLEMENT_NUMBER = table.Column<string>(type: "VARCHAR2(40)", maxLength: 40, nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HIRE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    TERMINATION_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    REASON = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SERVICE_YEARS = table.Column<decimal>(type: "DECIMAL(8,2)", precision: 8, scale: 2, nullable: false),
                    LAST_MONTHLY_SALARY = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    GRATUITY_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    UNUSED_LEAVE_DAYS = table.Column<decimal>(type: "DECIMAL(8,2)", precision: 8, scale: 2, nullable: false),
                    LEAVE_ENCASHMENT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    UNPAID_WAGES_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    OUTSTANDING_ADVANCE_DEDUCTION = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    UNAPPLIED_PENALTY_DEDUCTION = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    OTHER_ADJUSTMENTS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    NET_SETTLEMENT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    OUTSTANDING_CUSTODY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CUSTODY_CLEARED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    FINANCE_CLEARED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HR_CLEARED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SITE_MANAGER_CLEARED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CLEARANCE_OVERRIDE_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    APPROVED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    APPROVED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    FINALIZED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CALCULATION_NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    LEGAL_DISCLAIMER = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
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
                    table.PrimaryKey("PK_end_of_service_settlements", x => x.ID);
                    table.ForeignKey(
                        name: "FK_end_of_service_settlements_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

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
                name: "payroll_bank_payment_batches",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BATCH_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYROLL_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FORMAT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_EMPLOYEES_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ELIGIBLE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXCLUDED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_NET_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    GENERATED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    GENERATED_BY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    DOWNLOAD_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_DOWNLOADED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    VOID_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_batches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_PAYROLL_PERIODS_PAYROLL_PERIOD_ID",
                        column: x => x.PAYROLL_PERIOD_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_PERIODS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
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
                name: "employee_advance_repayments",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EMPLOYEE_ADVANCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INSTALLMENT_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DUE_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DUE_MONTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCHEDULED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    PAID_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAID_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    REFERENCE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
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
                    table.PrimaryKey("PK_employee_advance_repayments", x => x.ID);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_employee_advances_EMPLOYEE_ADVANCE_ID",
                        column: x => x.EMPLOYEE_ADVANCE_ID,
                        principalSchema: "HRMS",
                        principalTable: "employee_advances",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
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
                name: "payroll_bank_payment_items",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BATCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EMPLOYEE_CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    EMPLOYEE_NAME = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: false),
                    PAYMENT_CHANNEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BANK_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    BANK_BRANCH_CODE = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: true),
                    MASKED_ACCOUNT_NUMBER = table.Column<string>(type: "VARCHAR2(60)", maxLength: 60, nullable: true),
                    MASKED_IBAN = table.Column<string>(type: "VARCHAR2(60)", maxLength: 60, nullable: true),
                    ACCOUNT_HOLDER_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NET_PAYABLE_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    VALIDATION_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALIDATION_MESSAGE = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_items", x => x.ID);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_payroll_bank_payment_batches_BATCH_ID",
                        column: x => x.BATCH_ID,
                        principalSchema: "HRMS",
                        principalTable: "payroll_bank_payment_batches",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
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
                    SUBCONTRACTOR_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    MUSTER_BATCH_REF = table.Column<string>(type: "VARCHAR2(80)", maxLength: 80, nullable: true),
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
                name: "employee_custody",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTODY_NUMBER = table.Column<string>(type: "VARCHAR2(40)", maxLength: 40, nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROJECT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONSTRUCTION_SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ASSET_CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ASSET_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ASSET_CODE = table.Column<string>(type: "VARCHAR2(60)", maxLength: 60, nullable: false),
                    SERIAL_NUMBER = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    ESTIMATED_VALUE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    ISSUED_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    EXPECTED_RETURN_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    CONDITION_AT_ISSUE = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RETURNED_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    CONDITION_AT_RETURN = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: true),
                    RETURN_NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_employee_custody", x => x.ID);
                    table.ForeignKey(
                        name: "FK_employee_custody_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_employee_custody_construction_sites_CONSTRUCTION_SITE_ID",
                        column: x => x.CONSTRUCTION_SITE_ID,
                        principalSchema: "HRMS",
                        principalTable: "construction_sites",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_custody_hrms_projects_PROJECT_ID",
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
                name: "IX_employee_advance_repayments_EMPLOYEE_ADVANCE_ID",
                schema: "HRMS",
                table: "employee_advance_repayments",
                column: "EMPLOYEE_ADVANCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "employee_advance_repayments",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TENANT_ID",
                schema: "HRMS",
                table: "employee_advance_repayments",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TENANT_ID_DUE_YEAR_DUE_MONTH_STATUS",
                schema: "HRMS",
                table: "employee_advance_repayments",
                columns: new[] { "TENANT_ID", "DUE_YEAR", "DUE_MONTH", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TENANT_ID_EMPLOYEE_ADVANCE_ID_INSTALLMENT_NUMBER",
                schema: "HRMS",
                table: "employee_advance_repayments",
                columns: new[] { "TENANT_ID", "EMPLOYEE_ADVANCE_ID", "INSTALLMENT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_advances",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TENANT_ID",
                schema: "HRMS",
                table: "employee_advances",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TENANT_ID_ADVANCE_NUMBER",
                schema: "HRMS",
                table: "employee_advances",
                columns: new[] { "TENANT_ID", "ADVANCE_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_advances",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "employee_advances",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_CONSTRUCTION_SITE_ID",
                schema: "HRMS",
                table: "employee_custody",
                column: "CONSTRUCTION_SITE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_PROJECT_ID",
                schema: "HRMS",
                table: "employee_custody",
                column: "PROJECT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_custody",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TENANT_ID",
                schema: "HRMS",
                table: "employee_custody",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TENANT_ID_CUSTODY_NUMBER",
                schema: "HRMS",
                table: "employee_custody",
                columns: new[] { "TENANT_ID", "CUSTODY_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_custody",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "employee_custody",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "employee_penalties",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_penalties",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TENANT_ID",
                schema: "HRMS",
                table: "employee_penalties",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TENANT_ID_APPLY_YEAR_APPLY_MONTH_STATUS",
                schema: "HRMS",
                table: "employee_penalties",
                columns: new[] { "TENANT_ID", "APPLY_YEAR", "APPLY_MONTH", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TENANT_ID_PENALTY_NUMBER",
                schema: "HRMS",
                table: "employee_penalties",
                columns: new[] { "TENANT_ID", "PENALTY_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "employee_penalties",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "end_of_service_settlements",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TENANT_ID",
                schema: "HRMS",
                table: "end_of_service_settlements",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TENANT_ID_SETTLEMENT_NUMBER",
                schema: "HRMS",
                table: "end_of_service_settlements",
                columns: new[] { "TENANT_ID", "SETTLEMENT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "end_of_service_settlements",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "end_of_service_settlements",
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
                name: "IX_payroll_bank_payment_batches_PAYROLL_PERIOD_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_batches",
                column: "PAYROLL_PERIOD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_batches",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TENANT_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_batches",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TENANT_ID_BATCH_NUMBER",
                schema: "HRMS",
                table: "payroll_bank_payment_batches",
                columns: new[] { "TENANT_ID", "BATCH_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TENANT_ID_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_batches",
                columns: new[] { "TENANT_ID", "PAYROLL_RUN_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_BATCH_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_items",
                column: "BATCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_items",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_TENANT_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_items",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_TENANT_ID_BATCH_ID",
                schema: "HRMS",
                table: "payroll_bank_payment_items",
                columns: new[] { "TENANT_ID", "BATCH_ID" });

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
                name: "employee_advance_repayments",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "employee_custody",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "employee_penalties",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "end_of_service_settlements",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_items",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "project_labour_cost_lines",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "project_staff_assignments",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "employee_advances",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_batches",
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
                name: "BANK_ACCOUNT_HOLDER_NAME",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS");

            migrationBuilder.DropColumn(
                name: "BANK_BRANCH_CODE",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS");

            migrationBuilder.DropColumn(
                name: "PAYMENT_CHANNEL",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS");

            migrationBuilder.DropColumn(
                name: "IS_SUBJECT_TO_SOCIAL_INSURANCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "SUBCONTRACTOR_NAME",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "SUBCONTRACT_REFERENCE",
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
                name: "OVERTIME_CATEGORY",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "OVERTIME_MULTIPLIER",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "PROJECT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");
        }
    }
}
