using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddDiscoveryFields type.
    /// </summary>
    public partial class AddDiscoveryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BusinessType",
                table: "PlatformLeads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrimaryPriority",
                table: "PlatformLeads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TeamSize",
                table: "PlatformLeads",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DescriptionAr",
                table: "EditionCategories",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IconKey",
                table: "EditionCategories",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BusinessType",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "PrimaryPriority",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "TeamSize",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "DescriptionAr",
                table: "EditionCategories");

            migrationBuilder.DropColumn(
                name: "IconKey",
                table: "EditionCategories");
        }
    }
}
