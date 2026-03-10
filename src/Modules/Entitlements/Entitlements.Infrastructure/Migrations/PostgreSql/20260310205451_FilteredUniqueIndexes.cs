using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class FilteredUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true,
                filter: "\"is_deleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true,
                filter: "\"is_deleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                columns: new[] { "tenant_id", "feature_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                unique: true);
        }
    }
}
