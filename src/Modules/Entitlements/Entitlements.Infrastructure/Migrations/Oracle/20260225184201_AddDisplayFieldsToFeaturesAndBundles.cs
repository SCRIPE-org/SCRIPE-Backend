using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddDisplayFieldsToFeaturesAndBundles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CATEGORY",
                table: "Features",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEAR",
                table: "Features",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEEN",
                table: "Features",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISVISIBLEINUI",
                table: "Features",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SORTORDER",
                table: "Features",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEAR",
                table: "Bundles",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEEN",
                table: "Bundles",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CATEGORY",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEAR",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEEN",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "ISVISIBLEINUI",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "SORTORDER",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEAR",
                table: "Bundles");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEEN",
                table: "Bundles");
        }
    }
}
