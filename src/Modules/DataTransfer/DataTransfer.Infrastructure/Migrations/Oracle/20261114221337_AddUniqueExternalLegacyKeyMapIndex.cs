using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddUniqueExternalLegacyKeyMapIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_EXTERNAL_KEY",
                schema: "datatransfer",
                table: "external_legacy_key_maps");

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_EXTERNAL_KEY",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TENANT_ID", "ENTITY_KEY", "EXTERNAL_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_EXTERNAL_KEY",
                schema: "datatransfer",
                table: "external_legacy_key_maps");

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TENANT_ID_ENTITY_KEY_EXTERNAL_KEY",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TENANT_ID", "ENTITY_KEY", "EXTERNAL_KEY" });
        }
    }
}
