using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "customfields");

            migrationBuilder.RenameTable(
                name: "option_sets",
                newName: "option_sets",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "option_set_versions",
                newName: "option_set_versions",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "option_set_items",
                newName: "option_set_items",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_visibility_rules",
                newName: "field_visibility_rules",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_versions",
                newName: "field_versions",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_value_snapshots",
                newName: "field_value_snapshots",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_options",
                newName: "field_options",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_groups",
                newName: "field_groups",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "field_definitions",
                newName: "field_definitions",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "extensible_entity_types",
                newName: "extensible_entity_types",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "entity_field_values",
                newName: "entity_field_values",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "entity_field_value_options",
                newName: "entity_field_value_options",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "custom_fields",
                newName: "custom_fields",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "custom_field_values",
                newName: "custom_field_values",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "custom_field_tenant_encryption_keys",
                newName: "custom_field_tenant_encryption_keys",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "custom_field_migration_sessions",
                newName: "custom_field_migration_sessions",
                newSchema: "customfields");

            migrationBuilder.RenameTable(
                name: "custom_field_encryption_audit_logs",
                newName: "custom_field_encryption_audit_logs",
                newSchema: "customfields");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "option_sets",
                schema: "customfields",
                newName: "option_sets");

            migrationBuilder.RenameTable(
                name: "option_set_versions",
                schema: "customfields",
                newName: "option_set_versions");

            migrationBuilder.RenameTable(
                name: "option_set_items",
                schema: "customfields",
                newName: "option_set_items");

            migrationBuilder.RenameTable(
                name: "field_visibility_rules",
                schema: "customfields",
                newName: "field_visibility_rules");

            migrationBuilder.RenameTable(
                name: "field_versions",
                schema: "customfields",
                newName: "field_versions");

            migrationBuilder.RenameTable(
                name: "field_value_snapshots",
                schema: "customfields",
                newName: "field_value_snapshots");

            migrationBuilder.RenameTable(
                name: "field_options",
                schema: "customfields",
                newName: "field_options");

            migrationBuilder.RenameTable(
                name: "field_groups",
                schema: "customfields",
                newName: "field_groups");

            migrationBuilder.RenameTable(
                name: "field_definitions",
                schema: "customfields",
                newName: "field_definitions");

            migrationBuilder.RenameTable(
                name: "extensible_entity_types",
                schema: "customfields",
                newName: "extensible_entity_types");

            migrationBuilder.RenameTable(
                name: "entity_field_values",
                schema: "customfields",
                newName: "entity_field_values");

            migrationBuilder.RenameTable(
                name: "entity_field_value_options",
                schema: "customfields",
                newName: "entity_field_value_options");

            migrationBuilder.RenameTable(
                name: "custom_fields",
                schema: "customfields",
                newName: "custom_fields");

            migrationBuilder.RenameTable(
                name: "custom_field_values",
                schema: "customfields",
                newName: "custom_field_values");

            migrationBuilder.RenameTable(
                name: "custom_field_tenant_encryption_keys",
                schema: "customfields",
                newName: "custom_field_tenant_encryption_keys");

            migrationBuilder.RenameTable(
                name: "custom_field_migration_sessions",
                schema: "customfields",
                newName: "custom_field_migration_sessions");

            migrationBuilder.RenameTable(
                name: "custom_field_encryption_audit_logs",
                schema: "customfields",
                newName: "custom_field_encryption_audit_logs");
        }
    }
}
