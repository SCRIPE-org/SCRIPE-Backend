using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FilteredUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides",
                columns: new[] { "TENANTID", "FEATUREID" },
                unique: true,
                filter: "\"ISDELETED\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                unique: true,
                filter: "\"ISDELETED\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides",
                columns: new[] { "TENANTID", "FEATUREID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                unique: true);
        }
    }
}
