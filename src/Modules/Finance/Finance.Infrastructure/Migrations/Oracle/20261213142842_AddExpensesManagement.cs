using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddExpensesManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EXPENSE_CATEGORIES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(40)", maxLength: 40, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PARENT_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEFAULT_EXPENSE_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_EXPENSE_CATEGORIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EXPENSES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXPENSE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    EXPENSE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYEE_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    REFERENCE_NUMBER = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYMENT_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYMENT_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SETTLEMENT_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TAX_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SUBMITTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUBMITTED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPROVED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    APPROVED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REJECTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REJECTED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REJECTION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    POSTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    POSTED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNTING_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOURNAL_ENTRY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOURNAL_ENTRY_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANCELLATION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REVERSAL_JOURNAL_ENTRY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_EXPENSES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EXPENSE_ATTACHMENTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    EXPENSE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FILE_NAME = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    CONTENT_TYPE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    FILE_SIZE = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    DOCUMENT_MEDIA_ID = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_EXPENSE_ATTACHMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXPENSE_ATTACHMENTS_EXPENSES_EXPENSE_ID",
                        column: x => x.EXPENSE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "EXPENSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EXPENSE_HISTORIES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    EXPENSE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ACTOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTOR_DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    METADATA_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_EXPENSE_HISTORIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXPENSE_HISTORIES_EXPENSES_EXPENSE_ID",
                        column: x => x.EXPENSE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "EXPENSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EXPENSE_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    EXPENSE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINE_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXPENSE_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_EXPENSE_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXPENSE_LINES_EXPENSES_EXPENSE_ID",
                        column: x => x.EXPENSE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "EXPENSES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EXPENSE_ATTACHMENTS_EXPENSE_ID",
                schema: "FINANCE",
                table: "EXPENSE_ATTACHMENTS",
                column: "EXPENSE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPATT_EXP",
                schema: "FINANCE",
                table: "EXPENSE_ATTACHMENTS",
                columns: new[] { "TENANT_ID", "EXPENSE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPCAT_ACCT",
                schema: "FINANCE",
                table: "EXPENSE_CATEGORIES",
                columns: new[] { "TENANT_ID", "DEFAULT_EXPENSE_ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPCAT_PARENT",
                schema: "FINANCE",
                table: "EXPENSE_CATEGORIES",
                columns: new[] { "TENANT_ID", "PARENT_CATEGORY_ID" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_EXPCAT_SCOPE_CODE",
                schema: "FINANCE",
                table: "EXPENSE_CATEGORIES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EXPENSE_HISTORIES_EXPENSE_ID",
                schema: "FINANCE",
                table: "EXPENSE_HISTORIES",
                column: "EXPENSE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPHIS_EXP_AT",
                schema: "FINANCE",
                table: "EXPENSE_HISTORIES",
                columns: new[] { "TENANT_ID", "EXPENSE_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_EXPENSE_LINES_EXPENSE_ID",
                schema: "FINANCE",
                table: "EXPENSE_LINES",
                column: "EXPENSE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPLN_CAT_ACCT",
                schema: "FINANCE",
                table: "EXPENSE_LINES",
                columns: new[] { "TENANT_ID", "EXPENSE_ACCOUNT_ID", "CATEGORY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXPLN_ORG",
                schema: "FINANCE",
                table: "EXPENSE_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID", "DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_EXPLN_EXP_NUM",
                schema: "FINANCE",
                table: "EXPENSE_LINES",
                columns: new[] { "TENANT_ID", "EXPENSE_ID", "LINE_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXP_CAT_DT",
                schema: "FINANCE",
                table: "EXPENSES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "CATEGORY_ID", "EXPENSE_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXP_JE",
                schema: "FINANCE",
                table: "EXPENSES",
                columns: new[] { "TENANT_ID", "JOURNAL_ENTRY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXP_ORG_DT",
                schema: "FINANCE",
                table: "EXPENSES",
                columns: new[] { "TENANT_ID", "BRANCH_ID", "DEPARTMENT_ID", "EXPENSE_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_FIN_EXP_SCOPE_STAT_DT",
                schema: "FINANCE",
                table: "EXPENSES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "STATUS", "EXPENSE_DATE" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_EXP_SCOPE_NUM",
                schema: "FINANCE",
                table: "EXPENSES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "EXPENSE_NUMBER" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EXPENSE_ATTACHMENTS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "EXPENSE_CATEGORIES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "EXPENSE_HISTORIES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "EXPENSE_LINES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "EXPENSES",
                schema: "FINANCE");
        }
    }
}
