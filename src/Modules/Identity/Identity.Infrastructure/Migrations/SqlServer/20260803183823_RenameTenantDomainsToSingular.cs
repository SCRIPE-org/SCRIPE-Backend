using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the RenameTenantDomainsToSingular type.
    /// </summary>
    public partial class RenameTenantDomainsToSingular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantDomains_Tenants_TenantId",
                table: "TenantDomains");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantDomains",
                table: "TenantDomains");

            migrationBuilder.RenameTable(
                name: "TenantDomains",
                newName: "TenantDomain");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_TenantId_IsPrimary",
                table: "TenantDomain",
                newName: "IX_TenantDomain_TenantId_IsPrimary");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_TenantId",
                table: "TenantDomain",
                newName: "IX_TenantDomain_TenantId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_Domain",
                table: "TenantDomain",
                newName: "IX_TenantDomain_Domain");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantDomain",
                table: "TenantDomain",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantDomain_Tenants_TenantId",
                table: "TenantDomain",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantDomain_Tenants_TenantId",
                table: "TenantDomain");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantDomain",
                table: "TenantDomain");

            migrationBuilder.RenameTable(
                name: "TenantDomain",
                newName: "TenantDomains");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_TenantId_IsPrimary",
                table: "TenantDomains",
                newName: "IX_TenantDomains_TenantId_IsPrimary");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_TenantId",
                table: "TenantDomains",
                newName: "IX_TenantDomains_TenantId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_Domain",
                table: "TenantDomains",
                newName: "IX_TenantDomains_Domain");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantDomains",
                table: "TenantDomains",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantDomains_Tenants_TenantId",
                table: "TenantDomains",
                column: "TenantId",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
