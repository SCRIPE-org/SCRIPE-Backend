using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "business_type",
                table: "PlatformLeads",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "primary_priority",
                table: "PlatformLeads",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "team_size",
                table: "PlatformLeads",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_ar",
                table: "EditionCategories",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "icon_key",
                table: "EditionCategories",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "business_type",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "primary_priority",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "team_size",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "description_ar",
                table: "EditionCategories");

            migrationBuilder.DropColumn(
                name: "icon_key",
                table: "EditionCategories");
        }
    }
}
