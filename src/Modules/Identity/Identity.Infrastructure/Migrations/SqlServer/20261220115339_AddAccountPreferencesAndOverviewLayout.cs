using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAccountPreferencesAndOverviewLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OverviewLayoutJson",
                schema: "identity",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FontSizeScale",
                schema: "identity",
                table: "AdminPreferences",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<bool>(
                name: "HighContrastEnabled",
                schema: "identity",
                table: "AdminPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OverviewLayoutJson",
                schema: "identity",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "FontSizeScale",
                schema: "identity",
                table: "AdminPreferences");

            migrationBuilder.DropColumn(
                name: "HighContrastEnabled",
                schema: "identity",
                table: "AdminPreferences");
        }
    }
}
