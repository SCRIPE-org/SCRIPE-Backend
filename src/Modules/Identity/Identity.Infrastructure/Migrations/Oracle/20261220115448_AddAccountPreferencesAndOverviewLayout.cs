using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAccountPreferencesAndOverviewLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OVERVIEW_LAYOUT_JSON",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "CLOB",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FONT_SIZE_SCALE",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES",
                type: "VARCHAR2(16)",
                unicode: false,
                maxLength: 16,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<bool>(
                name: "HIGH_CONTRAST_ENABLED",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OVERVIEW_LAYOUT_JSON",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS");

            migrationBuilder.DropColumn(
                name: "FONT_SIZE_SCALE",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES");

            migrationBuilder.DropColumn(
                name: "HIGH_CONTRAST_ENABLED",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES");
        }
    }
}
