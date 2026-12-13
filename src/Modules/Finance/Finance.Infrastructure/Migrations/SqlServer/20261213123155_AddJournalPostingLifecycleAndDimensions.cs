using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddJournalPostingLifecycleAndDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "finance",
                table: "JournalEntryLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "finance",
                table: "JournalEntryLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                schema: "finance",
                table: "JournalEntries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedBy",
                schema: "finance",
                table: "JournalEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReversalReason",
                schema: "finance",
                table: "JournalEntries",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceModule",
                schema: "finance",
                table: "JournalEntries",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceReference",
                schema: "finance",
                table: "JournalEntries",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_TenantId_BranchId",
                schema: "finance",
                table: "JournalEntryLines",
                columns: new[] { "TenantId", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntryLines_TenantId_DepartmentId",
                schema: "finance",
                table: "JournalEntryLines",
                columns: new[] { "TenantId", "DepartmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_TenantId_LegalEntityId_SourceModule_SourceReference",
                schema: "finance",
                table: "JournalEntries",
                columns: new[] { "TenantId", "LegalEntityId", "SourceModule", "SourceReference" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_TenantId_BranchId",
                schema: "finance",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntryLines_TenantId_DepartmentId",
                schema: "finance",
                table: "JournalEntryLines");

            migrationBuilder.DropIndex(
                name: "IX_JournalEntries_TenantId_LegalEntityId_SourceModule_SourceReference",
                schema: "finance",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "finance",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "finance",
                table: "JournalEntryLines");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                schema: "finance",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                schema: "finance",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "ReversalReason",
                schema: "finance",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "SourceModule",
                schema: "finance",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "SourceReference",
                schema: "finance",
                table: "JournalEntries");
        }
    }
}
