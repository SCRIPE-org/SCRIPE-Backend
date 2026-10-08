using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldPlaceholders type.
    /// </summary>
    public partial class AddCustomFieldPlaceholders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PLACEHOLDER_AR",
                table: "CUSTOM_FIELDS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PLACEHOLDER_EN",
                table: "CUSTOM_FIELDS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PLACEHOLDER_AR",
                table: "CUSTOM_FIELDS");

            migrationBuilder.DropColumn(
                name: "PLACEHOLDER_EN",
                table: "CUSTOM_FIELDS");
        }
    }
}
