using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTypedUserAndTenantDisplayPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "sidebar_collapsed_by_default",
                schema: "identity",
                table: "user_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "allow_user_preference_override",
                schema: "identity",
                table: "tenant_settings",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "allowed_user_preference_paths_json",
                schema: "identity",
                table: "tenant_settings",
                type: "character varying(5000)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_language",
                schema: "identity",
                table: "tenant_settings",
                type: "character varying(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "default_sidebar_collapsed",
                schema: "identity",
                table: "tenant_settings",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_theme_mode",
                schema: "identity",
                table: "tenant_settings",
                type: "character varying(16)",
                unicode: false,
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sidebar_collapsed_by_default",
                schema: "identity",
                table: "user_preferences");

            migrationBuilder.DropColumn(
                name: "allow_user_preference_override",
                schema: "identity",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "allowed_user_preference_paths_json",
                schema: "identity",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "default_language",
                schema: "identity",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "default_sidebar_collapsed",
                schema: "identity",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "default_theme_mode",
                schema: "identity",
                table: "tenant_settings");
        }
    }
}
