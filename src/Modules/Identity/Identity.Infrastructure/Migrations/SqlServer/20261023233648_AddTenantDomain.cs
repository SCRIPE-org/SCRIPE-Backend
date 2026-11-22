using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTenantDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantDomain_Tenants_TenantId",
                schema: "identity",
                table: "TenantDomain"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantDomain",
                schema: "identity",
                table: "TenantDomain"
            );

            migrationBuilder.RenameTable(
                name: "TenantDomain",
                schema: "identity",
                newName: "TenantDomains",
                newSchema: "identity"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_TenantId_IsPrimary",
                schema: "identity",
                table: "TenantDomains",
                newName: "IX_TenantDomains_TenantId_IsPrimary"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_TenantId",
                schema: "identity",
                table: "TenantDomains",
                newName: "IX_TenantDomains_TenantId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomain_Domain",
                schema: "identity",
                table: "TenantDomains",
                newName: "IX_TenantDomains_Domain"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantDomains",
                schema: "identity",
                table: "TenantDomains",
                column: "Id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_TenantDomains_Tenants_TenantId",
                schema: "identity",
                table: "TenantDomains",
                column: "TenantId",
                principalSchema: "identity",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantDomains_Tenants_TenantId",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantDomains",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.RenameTable(
                name: "TenantDomains",
                schema: "identity",
                newName: "TenantDomain",
                newSchema: "identity"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_TenantId_IsPrimary",
                schema: "identity",
                table: "TenantDomain",
                newName: "IX_TenantDomain_TenantId_IsPrimary"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_TenantId",
                schema: "identity",
                table: "TenantDomain",
                newName: "IX_TenantDomain_TenantId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_TenantDomains_Domain",
                schema: "identity",
                table: "TenantDomain",
                newName: "IX_TenantDomain_Domain"
            );

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantDomain",
                schema: "identity",
                table: "TenantDomain",
                column: "Id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_TenantDomain_Tenants_TenantId",
                schema: "identity",
                table: "TenantDomain",
                column: "TenantId",
                principalSchema: "identity",
                principalTable: "Tenants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade
            );
        }
    }
}
