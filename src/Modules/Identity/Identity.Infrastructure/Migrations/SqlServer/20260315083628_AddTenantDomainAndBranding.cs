using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTenantDomainAndBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FaviconUrl",
                table: "TenantSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityProviderMode",
                table: "TenantSettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LoginHeadline",
                table: "TenantSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginSubtitle",
                table: "TenantSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SecondaryColor",
                table: "TenantSettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomainName",
                table: "Tenants",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_DomainName",
                table: "Tenants",
                column: "DomainName",
                unique: true,
                filter: "[DomainName] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tenants_DomainName",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "FaviconUrl",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "IdentityProviderMode",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "LoginHeadline",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "LoginSubtitle",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "SecondaryColor",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DomainName",
                table: "Tenants");
        }
    }
}
