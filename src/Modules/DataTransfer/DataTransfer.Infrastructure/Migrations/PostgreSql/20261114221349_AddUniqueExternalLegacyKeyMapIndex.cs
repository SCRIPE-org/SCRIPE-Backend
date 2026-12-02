using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddUniqueExternalLegacyKeyMapIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_tenant_id_entity_key_external_key",
                schema: "datatransfer",
                table: "external_legacy_key_maps"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_tenant_id_entity_key_external_key",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "tenant_id", "entity_key", "external_key" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_tenant_id_entity_key_external_key",
                schema: "datatransfer",
                table: "external_legacy_key_maps"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_tenant_id_entity_key_external_key",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "tenant_id", "entity_key", "external_key" }
            );
        }
    }
}
