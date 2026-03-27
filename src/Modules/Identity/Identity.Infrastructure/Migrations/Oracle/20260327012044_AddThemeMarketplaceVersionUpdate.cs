using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddThemeMarketplaceVersionUpdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AUTHPAGESBRANDINGJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 15000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DRAFTAUTHPAGESBRANDINGJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 15000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AUTHPAGESBRANDINGJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "DRAFTAUTHPAGESBRANDINGJSON",
                table: "TENANTSETTINGS");
        }
    }
}
