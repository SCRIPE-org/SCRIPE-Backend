using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_CustomFields",
                table: "CustomFields");

            migrationBuilder.RenameTable(
                name: "CustomFields",
                newName: "custom_fields");

            migrationBuilder.RenameIndex(
                name: "IX_CustomFields_tenant_id_entity_type_key_key",
                table: "custom_fields",
                newName: "IX_custom_fields_tenant_id_entity_type_key_key");

            migrationBuilder.RenameIndex(
                name: "IX_CustomFields_tenant_id",
                table: "custom_fields",
                newName: "IX_custom_fields_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_custom_fields",
                table: "custom_fields",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_custom_fields",
                table: "custom_fields");

            migrationBuilder.RenameTable(
                name: "custom_fields",
                newName: "CustomFields");

            migrationBuilder.RenameIndex(
                name: "IX_custom_fields_tenant_id_entity_type_key_key",
                table: "CustomFields",
                newName: "IX_CustomFields_tenant_id_entity_type_key_key");

            migrationBuilder.RenameIndex(
                name: "IX_custom_fields_tenant_id",
                table: "CustomFields",
                newName: "IX_CustomFields_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CustomFields",
                table: "CustomFields",
                column: "id");
        }
    }
}
