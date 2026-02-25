using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddDisplayFieldsToFeaturesAndBundles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "Features",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name_ar",
                table: "Features",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name_en",
                table: "Features",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_visible_in_u_i",
                table: "Features",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "sort_order",
                table: "Features",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "display_name_ar",
                table: "Bundles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name_en",
                table: "Bundles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "category",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "display_name_ar",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "display_name_en",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "is_visible_in_u_i",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "sort_order",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "display_name_ar",
                table: "Bundles");

            migrationBuilder.DropColumn(
                name: "display_name_en",
                table: "Bundles");
        }
    }
}
