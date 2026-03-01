using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddQuotaCounterTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCETYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    USED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESERVED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    POOLROOTTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    POOLMAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaCounters", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_ISDELETED",
                table: "QuotaCounters",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID",
                table: "QuotaCounters",
                column: "POOLROOTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID_RESOURCETYPE_ISDELETED",
                table: "QuotaCounters",
                columns: new[] { "POOLROOTTENANTID", "RESOURCETYPE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TENANTID",
                table: "QuotaCounters",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TENANTID_RESOURCETYPE",
                table: "QuotaCounters",
                columns: new[] { "TENANTID", "RESOURCETYPE" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuotaCounters");
        }
    }
}
