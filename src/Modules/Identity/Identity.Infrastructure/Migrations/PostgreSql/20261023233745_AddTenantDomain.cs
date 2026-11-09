using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTenantDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tenant_domain_tenants_tenant_id",
                schema: "identity",
                table: "tenant_domain"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_domain",
                schema: "identity",
                table: "tenant_domain"
            );

            migrationBuilder.RenameTable(
                name: "tenant_domain",
                schema: "identity",
                newName: "tenant_domains",
                newSchema: "identity"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_tenant_id_is_primary",
                schema: "identity",
                table: "tenant_domains",
                newName: "IX_tenant_domains_tenant_id_is_primary"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_tenant_id",
                schema: "identity",
                table: "tenant_domains",
                newName: "IX_tenant_domains_tenant_id"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domain_domain",
                schema: "identity",
                table: "tenant_domains",
                newName: "IX_tenant_domains_domain"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_domains",
                schema: "identity",
                table: "tenant_domains",
                column: "id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_domains_tenants_tenant_id",
                schema: "identity",
                table: "tenant_domains",
                column: "tenant_id",
                principalSchema: "identity",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tenant_domains_tenants_tenant_id",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_domains",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.RenameTable(
                name: "tenant_domains",
                schema: "identity",
                newName: "tenant_domain",
                newSchema: "identity"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_tenant_id_is_primary",
                schema: "identity",
                table: "tenant_domain",
                newName: "IX_tenant_domain_tenant_id_is_primary"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_tenant_id",
                schema: "identity",
                table: "tenant_domain",
                newName: "IX_tenant_domain_tenant_id"
            );

            migrationBuilder.RenameIndex(
                name: "IX_tenant_domains_domain",
                schema: "identity",
                table: "tenant_domain",
                newName: "IX_tenant_domain_domain"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_domain",
                schema: "identity",
                table: "tenant_domain",
                column: "id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_domain_tenants_tenant_id",
                schema: "identity",
                table: "tenant_domain",
                column: "tenant_id",
                principalSchema: "identity",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
