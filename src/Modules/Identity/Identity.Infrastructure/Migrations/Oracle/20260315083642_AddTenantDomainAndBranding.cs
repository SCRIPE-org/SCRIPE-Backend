using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantDomainAndBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FAVICONURL",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IDENTITYPROVIDERMODE",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LOGINHEADLINE",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LOGINSUBTITLE",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SECONDARYCOLOR",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DOMAINNAME",
                table: "TENANTS",
                type: "VARCHAR2(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_DOMAINNAME",
                table: "TENANTS",
                column: "DOMAINNAME",
                unique: true,
                filter: "[DomainName] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TENANTS_DOMAINNAME",
                table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "FAVICONURL",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "IDENTITYPROVIDERMODE",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "LOGINHEADLINE",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "LOGINSUBTITLE",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "SECONDARYCOLOR",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "DOMAINNAME",
                table: "TENANTS");
        }
    }
}
