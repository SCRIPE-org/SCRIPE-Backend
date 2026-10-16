using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "compliance");

            migrationBuilder.RenameTable(
                name: "retention_policies",
                newName: "retention_policies",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "retention_executions",
                newName: "retention_executions",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "regulation_profiles",
                newName: "regulation_profiles",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "dsr_status_histories",
                newName: "dsr_status_histories",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "dsr_module_executions",
                newName: "dsr_module_executions",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "data_subject_requests",
                newName: "data_subject_requests",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "data_inventory_items",
                newName: "data_inventory_items",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "consent_snapshots",
                newName: "consent_snapshots",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "consent_records",
                newName: "consent_records",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "consent_purposes",
                newName: "consent_purposes",
                newSchema: "compliance");

            migrationBuilder.RenameTable(
                name: "compliance_reports",
                newName: "compliance_reports",
                newSchema: "compliance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "retention_policies",
                schema: "compliance",
                newName: "retention_policies");

            migrationBuilder.RenameTable(
                name: "retention_executions",
                schema: "compliance",
                newName: "retention_executions");

            migrationBuilder.RenameTable(
                name: "regulation_profiles",
                schema: "compliance",
                newName: "regulation_profiles");

            migrationBuilder.RenameTable(
                name: "dsr_status_histories",
                schema: "compliance",
                newName: "dsr_status_histories");

            migrationBuilder.RenameTable(
                name: "dsr_module_executions",
                schema: "compliance",
                newName: "dsr_module_executions");

            migrationBuilder.RenameTable(
                name: "data_subject_requests",
                schema: "compliance",
                newName: "data_subject_requests");

            migrationBuilder.RenameTable(
                name: "data_inventory_items",
                schema: "compliance",
                newName: "data_inventory_items");

            migrationBuilder.RenameTable(
                name: "consent_snapshots",
                schema: "compliance",
                newName: "consent_snapshots");

            migrationBuilder.RenameTable(
                name: "consent_records",
                schema: "compliance",
                newName: "consent_records");

            migrationBuilder.RenameTable(
                name: "consent_purposes",
                schema: "compliance",
                newName: "consent_purposes");

            migrationBuilder.RenameTable(
                name: "compliance_reports",
                schema: "compliance",
                newName: "compliance_reports");
        }
    }
}
