using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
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
                name: "IX_Teams_TenantId",
                table: "Teams",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_TenantId",
                table: "Sites",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LegalEntities_TenantId",
                table: "LegalEntities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TenantId",
                table: "Departments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_TenantId",
                table: "BusinessUnits",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TenantId",
                table: "Branches",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Teams_TenantId",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Sites_TenantId",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_LegalEntities_TenantId",
                table: "LegalEntities");

            migrationBuilder.DropIndex(
                name: "IX_Departments_TenantId",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_TenantId",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_Branches_TenantId",
                table: "Branches");
        }
    }
}
