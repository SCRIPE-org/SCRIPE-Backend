using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UpdateTheSytemDefaultsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "dashboard_theme_json",
                table: "system_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_company_name",
                table: "system_settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_favicon_url",
                table: "system_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_login_headline",
                table: "system_settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_login_subtitle",
                table: "system_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_logo_url",
                table: "system_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_primary_color",
                table: "system_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_privacy_policy_url",
                table: "system_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_secondary_color",
                table: "system_settings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "default_terms_of_service_url",
                table: "system_settings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "draft_branding_json",
                table: "system_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "login_branding_json",
                table: "system_settings",
                type: "character varying(20000)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "settings_version",
                table: "system_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "slot_config_json",
                table: "system_settings",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "dashboard_theme_json",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_company_name",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_favicon_url",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_login_headline",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_login_subtitle",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_logo_url",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_primary_color",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_privacy_policy_url",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_secondary_color",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "default_terms_of_service_url",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "draft_branding_json",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "login_branding_json",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "settings_version",
                table: "system_settings");

            migrationBuilder.DropColumn(
                name: "slot_config_json",
                table: "system_settings");
        }
    }
}
