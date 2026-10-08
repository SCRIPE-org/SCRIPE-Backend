using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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
                name: "BUSINESSTYPE",
                table: "PlatformLeads",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PRIMARYPRIORITY",
                table: "PlatformLeads",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TEAMSIZE",
                table: "PlatformLeads",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DESCRIPTIONAR",
                table: "EditionCategories",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ICONKEY",
                table: "EditionCategories",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BUSINESSTYPE",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "PRIMARYPRIORITY",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "TEAMSIZE",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "DESCRIPTIONAR",
                table: "EditionCategories");

            migrationBuilder.DropColumn(
                name: "ICONKEY",
                table: "EditionCategories");
        }
    }
}
