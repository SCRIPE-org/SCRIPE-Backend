using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase06_Sprint01_PayrollFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PAYROLL_PERIODS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MONTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PAYROLL_PERIODS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYROLL_RUNS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RUN_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RUN_DATE = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_GROSS_EARNINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL_NET_PAYABLE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    TOTAL_EMPLOYEES_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEEDS_REVIEW_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_PAYROLL_RUNS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_RUNS_PAYROLL_PERIODS_PAYROLL_PERIOD_ID",
                        column: x => x.PAYROLL_PERIOD_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_PERIODS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYROLL_EMPLOYEE_RESULTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WAGE_BASIS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BASE_RATE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    BASE_EARNINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    RECURRING_ALLOWANCES = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    ONE_OFF_EARNINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    APPROVED_OVERTIME_EARNINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    RECORDED_DEDUCTIONS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    GROSS_EARNINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    EMPLOYEE_STATUTORY_WITHHOLDINGS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    EMPLOYER_STATUTORY_CONTRIBUTIONS = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    NET_PAYABLE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    REQUIRES_REVIEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVIEW_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PAYROLL_EMPLOYEE_RESULTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_PAYROLL_EMPLOYEE_RESULTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PAYROLL_LINE_ITEMS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_EMPLOYEE_RESULT_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: false
                    ),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CALCULATION_DETAILS = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_PENDING_REVIEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PAYROLL_LINE_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_LINE_ITEMS_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_EMPLOYEE_RESULT_ID",
                        column: x => x.PAYROLL_EMPLOYEE_RESULT_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_EMPLOYEE_RESULTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "PAYROLL_RUN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_TENANT_ID_PAYROLL_RUN_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                columns: new[] { "TENANT_ID", "PAYROLL_RUN_ID", "STAFF_MEMBER_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_PAYROLL_EMPLOYEE_RESULT_ID",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                column: "PAYROLL_EMPLOYEE_RESULT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_TENANT_ID_PAYROLL_EMPLOYEE_RESULT_ID_LINE_TYPE",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                columns: new[] { "TENANT_ID", "PAYROLL_EMPLOYEE_RESULT_ID", "LINE_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_PERIODS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_PERIODS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_PERIODS_TENANT_ID_YEAR_MONTH",
                schema: "HRMS",
                table: "PAYROLL_PERIODS",
                columns: new[] { "TENANT_ID", "YEAR", "MONTH" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_PAYROLL_PERIOD_ID",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                column: "PAYROLL_PERIOD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID_RUN_NUMBER",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                columns: new[] { "TENANT_ID", "RUN_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PAYROLL_LINE_ITEMS", schema: "HRMS");

            migrationBuilder.DropTable(name: "PAYROLL_EMPLOYEE_RESULTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "PAYROLL_RUNS", schema: "HRMS");

            migrationBuilder.DropTable(name: "PAYROLL_PERIODS", schema: "HRMS");
        }
    }
}
