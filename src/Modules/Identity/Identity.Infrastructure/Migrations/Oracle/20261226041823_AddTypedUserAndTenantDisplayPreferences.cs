using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTypedUserAndTenantDisplayPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SIDEBAR_COLLAPSED_BY_DEFAULT",
                schema: "IDENTITY",
                table: "USER_PREFERENCES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ALLOWED_USER_PREFERENCE_PATHS_JSON",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "CLOB",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOW_USER_PREFERENCE_OVERRIDE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULT_LANGUAGE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "VARCHAR2(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DEFAULT_SIDEBAR_COLLAPSED",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULT_THEME_MODE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "VARCHAR2(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SIDEBAR_COLLAPSED_BY_DEFAULT",
                schema: "IDENTITY",
                table: "USER_PREFERENCES");

            migrationBuilder.DropColumn(
                name: "ALLOWED_USER_PREFERENCE_PATHS_JSON",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropColumn(
                name: "ALLOW_USER_PREFERENCE_OVERRIDE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULT_LANGUAGE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULT_SIDEBAR_COLLAPSED",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULT_THEME_MODE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");
        }
    }
}
