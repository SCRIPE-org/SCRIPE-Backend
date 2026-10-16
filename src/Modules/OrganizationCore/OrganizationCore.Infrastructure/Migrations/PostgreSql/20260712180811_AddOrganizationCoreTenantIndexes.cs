using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOrganizationCoreTenantIndexes type.
    /// </summary>
    public partial class AddOrganizationCoreTenantIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Teams_tenant_id",
                table: "Teams",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_tenant_id",
                table: "Sites",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_LegalEntities_tenant_id",
                table: "LegalEntities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_tenant_id",
                table: "Departments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_tenant_id",
                table: "BusinessUnits",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_tenant_id",
                table: "Branches",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Teams_tenant_id",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Sites_tenant_id",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_LegalEntities_tenant_id",
                table: "LegalEntities");

            migrationBuilder.DropIndex(
                name: "IX_Departments_tenant_id",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_tenant_id",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_Branches_tenant_id",
                table: "Branches");
        }
    }
}
