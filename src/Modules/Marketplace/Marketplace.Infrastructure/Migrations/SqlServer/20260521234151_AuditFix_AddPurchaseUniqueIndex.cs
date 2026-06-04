using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AuditFix_AddPurchaseUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AppPurchases_TenantId_AppListingId",
                table: "AppPurchases",
                columns: new[] { "TenantId", "AppListingId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppPurchases_TenantId_AppListingId",
                table: "AppPurchases");
        }
    }
}
