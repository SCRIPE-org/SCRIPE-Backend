using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddAccountPreferencesAndOverviewLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "overview_layout_json",
                schema: "identity",
                table: "tenant_settings",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "font_size_scale",
                schema: "identity",
                table: "admin_preferences",
                type: "character varying(16)",
                unicode: false,
                maxLength: 16,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<bool>(
                name: "high_contrast_enabled",
                schema: "identity",
                table: "admin_preferences",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "overview_layout_json",
                schema: "identity",
                table: "tenant_settings");

            migrationBuilder.DropColumn(
                name: "font_size_scale",
                schema: "identity",
                table: "admin_preferences");

            migrationBuilder.DropColumn(
                name: "high_contrast_enabled",
                schema: "identity",
                table: "admin_preferences");
        }
    }
}
