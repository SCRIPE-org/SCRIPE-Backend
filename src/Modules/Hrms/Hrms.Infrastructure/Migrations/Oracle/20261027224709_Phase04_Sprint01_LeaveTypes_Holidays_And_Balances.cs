using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase04_Sprint01_LeaveTypes_Holidays_And_Balances : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LEAVE_BALANCE_MOVEMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LEAVE_BALANCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MOVEMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    BALANCE_AFTER = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    REFERENCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_LEAVE_BALANCE_MOVEMENTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAVE_BALANCES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAVE_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENTITLED_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    OPENING_BALANCE_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    CARRIED_OVER_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    ADJUSTED_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    USED_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    PRIOR_SERVICE_YEARS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HAS_VERIFIED_DISABILITY = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    IS_HAZARDOUS_LOCATION = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COMPANY_POLICY_DAYS_OVERRIDE = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: true
                    ),
                    ENTITLEMENT_RULE_APPLIED = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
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
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAVE_BALANCES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAVE_TYPES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEDUCTS_FROM_ANNUAL_BALANCE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    MAX_CONSECUTIVE_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAX_DAYS_PER_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    REQUIRES_ATTACHMENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PAID = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_LEAVE_TYPES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PUBLIC_HOLIDAYS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_PUBLIC_HOLIDAYS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_LEAVE_BALANCE_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                column: "LEAVE_BALANCE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCES_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCES_TENANT_ID_STAFF_MEMBER_ID_LEAVE_YEAR",
                schema: "HRMS",
                table: "LEAVE_BALANCES",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "LEAVE_YEAR" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_TYPES_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_TYPES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_TYPES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "LEAVE_TYPES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PUBLIC_HOLIDAYS_TENANT_ID",
                schema: "HRMS",
                table: "PUBLIC_HOLIDAYS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PUBLIC_HOLIDAYS_TENANT_ID_DATE_BRANCH_ID",
                schema: "HRMS",
                table: "PUBLIC_HOLIDAYS",
                columns: new[] { "TENANT_ID", "DATE", "BRANCH_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"BRANCH_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "LEAVE_BALANCE_MOVEMENTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "LEAVE_BALANCES", schema: "HRMS");

            migrationBuilder.DropTable(name: "LEAVE_TYPES", schema: "HRMS");

            migrationBuilder.DropTable(name: "PUBLIC_HOLIDAYS", schema: "HRMS");
        }
    }
}
