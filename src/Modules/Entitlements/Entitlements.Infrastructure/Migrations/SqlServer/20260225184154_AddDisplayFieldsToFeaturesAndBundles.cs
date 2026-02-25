using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddDisplayFieldsToFeaturesAndBundles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Features",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameAr",
                table: "Features",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameEn",
                table: "Features",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsVisibleInUI",
                table: "Features",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Features",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameAr",
                table: "Bundles",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameEn",
                table: "Bundles",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DisplayNameAr",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DisplayNameEn",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "IsVisibleInUI",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DisplayNameAr",
                table: "Bundles");

            migrationBuilder.DropColumn(
                name: "DisplayNameEn",
                table: "Bundles");
        }
    }
}
