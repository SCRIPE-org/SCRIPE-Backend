using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTypedUserAndTenantDisplayPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SidebarCollapsedByDefault",
                schema: "identity",
                table: "UserPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowUserPreferenceOverride",
                schema: "identity",
                table: "TenantSettings",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AllowedUserPreferencePathsJson",
                schema: "identity",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultLanguage",
                schema: "identity",
                table: "TenantSettings",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultSidebarCollapsed",
                schema: "identity",
                table: "TenantSettings",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultThemeMode",
                schema: "identity",
                table: "TenantSettings",
                type: "varchar(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SidebarCollapsedByDefault",
                schema: "identity",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "AllowUserPreferenceOverride",
                schema: "identity",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AllowedUserPreferencePathsJson",
                schema: "identity",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DefaultLanguage",
                schema: "identity",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DefaultSidebarCollapsed",
                schema: "identity",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DefaultThemeMode",
                schema: "identity",
                table: "TenantSettings");
        }
    }
}
