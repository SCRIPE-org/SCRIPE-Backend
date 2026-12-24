using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAdvancesPenaltiesCustodyStatutoryAndBankFiles : Migration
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
                name: "payroll_bank_payment_items",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "employee_advances",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_batches",
                schema: "HRMS");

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
        }
    }
}
