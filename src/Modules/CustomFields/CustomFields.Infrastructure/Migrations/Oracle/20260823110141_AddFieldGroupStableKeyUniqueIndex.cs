using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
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
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY",
                table: "FIELD_GROUPS");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY_STABLE_KEY",
                table: "FIELD_GROUPS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY_STABLE_KEY",
                table: "FIELD_GROUPS");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY",
                table: "FIELD_GROUPS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY" });
        }
    }
}
