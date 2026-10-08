using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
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
                name: "IX_Teams_TENANTID",
                table: "Teams",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Sites_TENANTID",
                table: "Sites",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_LegalEntities_TENANTID",
                table: "LegalEntities",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TENANTID",
                table: "Departments",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessUnits_TENANTID",
                table: "BusinessUnits",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TENANTID",
                table: "Branches",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Teams_TENANTID",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Sites_TENANTID",
                table: "Sites");

            migrationBuilder.DropIndex(
                name: "IX_LegalEntities_TENANTID",
                table: "LegalEntities");

            migrationBuilder.DropIndex(
                name: "IX_Departments_TENANTID",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_BusinessUnits_TENANTID",
                table: "BusinessUnits");

            migrationBuilder.DropIndex(
                name: "IX_Branches_TENANTID",
                table: "Branches");
        }
    }
}
