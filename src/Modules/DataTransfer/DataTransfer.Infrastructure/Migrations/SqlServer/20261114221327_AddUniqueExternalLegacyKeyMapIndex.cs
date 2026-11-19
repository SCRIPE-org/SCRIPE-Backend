using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddUniqueExternalLegacyKeyMapIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_TenantId_EntityKey_ExternalKey",
                schema: "datatransfer",
                table: "external_legacy_key_maps"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TenantId_EntityKey_ExternalKey",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TenantId", "EntityKey", "ExternalKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_legacy_key_maps_TenantId_EntityKey_ExternalKey",
                schema: "datatransfer",
                table: "external_legacy_key_maps"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_legacy_key_maps_TenantId_EntityKey_ExternalKey",
                schema: "datatransfer",
                table: "external_legacy_key_maps",
                columns: new[] { "TenantId", "EntityKey", "ExternalKey" }
            );
        }
    }
}
