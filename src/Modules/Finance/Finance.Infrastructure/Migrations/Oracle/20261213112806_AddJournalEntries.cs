using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddJournalEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JOURNAL_ENTRIES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACCOUNTING_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTRY_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    ENTRY_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    REFERENCE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_DEBIT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_CREDIT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    POSTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    POSTED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REVERSAL_OF_ENTRY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REVERSED_BY_ENTRY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_JOURNAL_ENTRIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "JOURNAL_ENTRY_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    JOURNAL_ENTRY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACCOUNTING_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINE_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DEBIT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CREDIT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_JOURNAL_ENTRY_LINES", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRIES_TENANT_ID_LEGAL_ENTITY_ID_ACCOUNTING_PERIOD_ID_ENTRY_DATE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "ACCOUNTING_PERIOD_ID", "ENTRY_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRIES_TENANT_ID_LEGAL_ENTITY_ID_STATUS_ENTRY_DATE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "STATUS", "ENTRY_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRIES_TENANT_ID_REVERSAL_OF_ENTRY_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                columns: new[] { "TENANT_ID", "REVERSAL_OF_ENTRY_ID" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_JE_SCOPE_NUM",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "ENTRY_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRY_LINES_TENANT_ID_LEGAL_ENTITY_ID_ACCOUNTING_ACCOUNT_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "ACCOUNTING_ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_JEL_ENTRY_LINE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                columns: new[] { "TENANT_ID", "JOURNAL_ENTRY_ID", "LINE_NUMBER" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JOURNAL_ENTRIES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "JOURNAL_ENTRY_LINES",
                schema: "FINANCE");
        }
    }
}
