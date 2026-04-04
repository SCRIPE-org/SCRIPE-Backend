using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddDraftDashboardThemeJson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "SYSTEMSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "DRAFTDASHBOARDTHEMEJSON",
                table: "SYSTEMSETTINGS");
        }
    }
}
