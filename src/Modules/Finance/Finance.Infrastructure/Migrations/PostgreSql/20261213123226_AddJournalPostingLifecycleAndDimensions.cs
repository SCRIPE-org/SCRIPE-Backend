using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddJournalPostingLifecycleAndDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "finance",
                table: "journal_entry_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "finance",
                table: "journal_entry_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "approved_at",
                schema: "finance",
                table: "journal_entries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "approved_by",
                schema: "finance",
                table: "journal_entries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reversal_reason",
                schema: "finance",
                table: "journal_entries",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_module",
                schema: "finance",
                table: "journal_entries",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_reference",
                schema: "finance",
                table: "journal_entries",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_journal_entry_lines_tenant_id_branch_id",
                schema: "finance",
                table: "journal_entry_lines",
                columns: new[] { "tenant_id", "branch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_journal_entry_lines_tenant_id_department_id",
                schema: "finance",
                table: "journal_entry_lines",
                columns: new[] { "tenant_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_journal_entries_tenant_id_legal_entity_id_source_module_sou~",
                schema: "finance",
                table: "journal_entries",
                columns: new[] { "tenant_id", "legal_entity_id", "source_module", "source_reference" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_journal_entry_lines_tenant_id_branch_id",
                schema: "finance",
                table: "journal_entry_lines");

            migrationBuilder.DropIndex(
                name: "IX_journal_entry_lines_tenant_id_department_id",
                schema: "finance",
                table: "journal_entry_lines");

            migrationBuilder.DropIndex(
                name: "IX_journal_entries_tenant_id_legal_entity_id_source_module_sou~",
                schema: "finance",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "finance",
                table: "journal_entry_lines");

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "finance",
                table: "journal_entry_lines");

            migrationBuilder.DropColumn(
                name: "approved_at",
                schema: "finance",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "approved_by",
                schema: "finance",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "reversal_reason",
                schema: "finance",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "source_module",
                schema: "finance",
                table: "journal_entries");

            migrationBuilder.DropColumn(
                name: "source_reference",
                schema: "finance",
                table: "journal_entries");
        }
    }
}
