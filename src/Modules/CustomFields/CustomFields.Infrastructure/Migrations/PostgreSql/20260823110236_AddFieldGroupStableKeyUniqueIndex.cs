using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFieldGroupStableKeyUniqueIndex type.
    /// </summary>
    public partial class AddFieldGroupStableKeyUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_field_groups_tenant_id_entity_type_key",
                table: "field_groups");

            migrationBuilder.CreateIndex(
                name: "IX_field_groups_tenant_id_entity_type_key_stable_key",
                table: "field_groups",
                columns: new[] { "tenant_id", "entity_type_key", "stable_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_field_groups_tenant_id_entity_type_key_stable_key",
                table: "field_groups");

            migrationBuilder.CreateIndex(
                name: "IX_field_groups_tenant_id_entity_type_key",
                table: "field_groups",
                columns: new[] { "tenant_id", "entity_type_key" });
        }
    }
}
