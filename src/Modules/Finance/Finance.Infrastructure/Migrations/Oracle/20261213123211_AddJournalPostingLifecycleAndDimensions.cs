using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddJournalPostingLifecycleAndDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "APPROVED_AT",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "APPROVED_BY",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REVERSAL_REASON",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_MODULE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                type: "VARCHAR2(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRY_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRY_LINES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_JOURNAL_ENTRIES_TENANT_ID_LEGAL_ENTITY_ID_SOURCE_MODULE_SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES",
                columns: new[] { "TENANT_ID", "LEGAL_ENTITY_ID", "SOURCE_MODULE", "SOURCE_REFERENCE" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JOURNAL_ENTRY_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES");

            migrationBuilder.DropIndex(
                name: "IX_JOURNAL_ENTRY_LINES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES");

            migrationBuilder.DropIndex(
                name: "IX_JOURNAL_ENTRIES_TENANT_ID_LEGAL_ENTITY_ID_SOURCE_MODULE_SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES");

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "FINANCE",
                table: "JOURNAL_ENTRY_LINES");

            migrationBuilder.DropColumn(
                name: "APPROVED_AT",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");

            migrationBuilder.DropColumn(
                name: "APPROVED_BY",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");

            migrationBuilder.DropColumn(
                name: "REVERSAL_REASON",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");

            migrationBuilder.DropColumn(
                name: "SOURCE_MODULE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");

            migrationBuilder.DropColumn(
                name: "SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "JOURNAL_ENTRIES");
        }
    }
}
