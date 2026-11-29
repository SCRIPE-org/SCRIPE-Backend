using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_DOMAIN_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN"
            );

            migrationBuilder.RenameTable(
                name: "TENANT_DOMAIN",
                schema: "IDENTITY",
                newName: "TENANT_DOMAINS",
                newSchema: "IDENTITY"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID_IS_PRIMARY",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                newName: "IX_TENANT_DOMAINS_TENANT_ID_IS_PRIMARY"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                newName: "IX_TENANT_DOMAINS_TENANT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAIN_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                newName: "IX_TENANT_DOMAINS_DOMAIN"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_DOMAINS",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                column: "ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_DOMAINS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                column: "TENANT_ID",
                principalSchema: "IDENTITY",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_DOMAINS_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_DOMAINS",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.RenameTable(
                name: "TENANT_DOMAINS",
                schema: "IDENTITY",
                newName: "TENANT_DOMAIN",
                newSchema: "IDENTITY"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAINS_TENANT_ID_IS_PRIMARY",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_TENANT_ID_IS_PRIMARY"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAINS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_TENANT_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_DOMAINS_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                newName: "IX_TENANT_DOMAIN_DOMAIN"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_DOMAIN",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                column: "ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_DOMAIN_TENANTS_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_DOMAIN",
                column: "TENANT_ID",
                principalSchema: "IDENTITY",
                principalTable: "TENANTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
