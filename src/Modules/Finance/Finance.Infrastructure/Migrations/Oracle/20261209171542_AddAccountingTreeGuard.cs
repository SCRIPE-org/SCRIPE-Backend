using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAccountingTreeGuard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ACCOUNTING_TREE_GUARDS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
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
                    table.PrimaryKey("PK_ACCOUNTING_TREE_GUARDS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "UX_FIN_ACCT_TREE_SCOPE",
                schema: "FINANCE",
                table: "ACCOUNTING_TREE_GUARDS",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ACCOUNTING_TREE_GUARDS",
                schema: "FINANCE");
        }
    }
}
