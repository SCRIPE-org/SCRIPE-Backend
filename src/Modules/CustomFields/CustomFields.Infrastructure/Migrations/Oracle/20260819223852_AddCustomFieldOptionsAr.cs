using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldOptionsAr type.
    /// </summary>
    public partial class AddCustomFieldOptionsAr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OPTIONS_AR",
                table: "CUSTOM_FIELDS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OPTIONS_AR",
                table: "CUSTOM_FIELDS");
        }
    }
}
