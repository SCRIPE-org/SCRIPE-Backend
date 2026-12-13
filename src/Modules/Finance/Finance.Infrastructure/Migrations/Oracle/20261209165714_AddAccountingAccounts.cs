using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAccountingAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ACCOUNTING_ACCOUNTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARENT_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NORMAL_BALANCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_POSTABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ACCOUNTING_ACCOUNTS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ACCOUNTING_ACCOUNTS_TENANT_ID_LEGAL_ENTITY_ID_PARENT_ACCOUNT_ID",
                schema: "FINANCE",
                table: "ACCOUNTING_ACCOUNTS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "PARENT_ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_ACCT_SCOPE_CODE",
                schema: "FINANCE",
                table: "ACCOUNTING_ACCOUNTS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "CODE" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ACCOUNTING_ACCOUNTS",
                schema: "FINANCE");
        }
    }
}
