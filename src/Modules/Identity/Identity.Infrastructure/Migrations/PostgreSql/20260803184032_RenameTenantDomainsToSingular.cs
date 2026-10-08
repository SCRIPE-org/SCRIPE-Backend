using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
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
                name: "FK_tenant_domains_tenants_tenant_id",
                table: "tenant_domains");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_domains",
                table: "tenant_domains");

            migrationBuilder.RenameTable(
                name: "tenant_domains",
                newName: "tenant_domain");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_tenant_id_is_primary",
                table: "tenant_domain",
                newName: "IX_tenant_domain_tenant_id_is_primary");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_tenant_id",
                table: "tenant_domain",
                newName: "IX_tenant_domain_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_domain",
                table: "tenant_domain",
                newName: "IX_tenant_domain_domain");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_domain",
                table: "tenant_domain",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_domain_tenants_tenant_id",
                table: "tenant_domain",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tenant_domain_tenants_tenant_id",
                table: "tenant_domain");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_domain",
                table: "tenant_domain");

            migrationBuilder.RenameTable(
                name: "tenant_domain",
                newName: "tenant_domains");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_tenant_id_is_primary",
                table: "tenant_domains",
                newName: "IX_tenant_domains_tenant_id_is_primary");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_tenant_id",
                table: "tenant_domains",
                newName: "IX_tenant_domains_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_domain",
                table: "tenant_domains",
                newName: "IX_tenant_domains_domain");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_domains",
                table: "tenant_domains",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_domains_tenants_tenant_id",
                table: "tenant_domains",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
