using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTenantDomainAndBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "domain_name",
                table: "tenants",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "favicon_url",
                table: "tenant_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "identity_provider_mode",
                table: "tenant_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "login_headline",
                table: "tenant_settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "login_subtitle",
                table: "tenant_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "secondary_color",
                table: "tenant_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenants_domain_name",
                table: "tenants",
                column: "domain_name",
                unique: true,
                filter: "[DomainName] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_tenants_domain_name",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "domain_name",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "favicon_url",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "identity_provider_mode",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "login_headline",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "login_subtitle",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "secondary_color",
                table: "tenant_settings");
        }
    }
}
