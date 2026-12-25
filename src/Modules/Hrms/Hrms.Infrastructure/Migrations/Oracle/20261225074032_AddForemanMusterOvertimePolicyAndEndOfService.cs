using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddForemanMusterOvertimePolicyAndEndOfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "MUSTER_BATCH_REF",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                type: "VARCHAR2(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SUBCONTRACTOR_NAME",
                schema: "HRMS",
                table: "daily_wage_attendance_entries",
                type: "VARCHAR2(150)",
                maxLength: 150,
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "end_of_service_settlements",
                schema: "HRMS");

            migrationBuilder.DropColumn(
                name: "SUBCONTRACTOR_NAME",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "SUBCONTRACT_REFERENCE",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropColumn(
                name: "MUSTER_BATCH_REF",
                schema: "HRMS",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "SUBCONTRACTOR_NAME",
                schema: "HRMS",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "OVERTIME_CATEGORY",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");

            migrationBuilder.DropColumn(
                name: "OVERTIME_MULTIPLIER",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS");
        }
    }
}
