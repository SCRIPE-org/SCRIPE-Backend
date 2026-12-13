using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAccountingPeriods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ACCOUNTING_PERIODS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FISCAL_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PERIOD_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CLOSED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CLOSED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LOCKED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LOCKED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ACCOUNTING_PERIODS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ACCOUNTING_PERIODS_TENANT_ID_LEGAL_ENTITY_ID_START_DATE_END_DATE",
                schema: "FINANCE",
                table: "ACCOUNTING_PERIODS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "START_DATE", "END_DATE" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_PERIOD_FISCAL_NUM",
                schema: "FINANCE",
                table: "ACCOUNTING_PERIODS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "FISCAL_YEAR", "PERIOD_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FIN_PERIOD_SCOPE_CODE",
                schema: "FINANCE",
                table: "ACCOUNTING_PERIODS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "CODE" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ACCOUNTING_PERIODS",
                schema: "FINANCE");
        }
    }
}
