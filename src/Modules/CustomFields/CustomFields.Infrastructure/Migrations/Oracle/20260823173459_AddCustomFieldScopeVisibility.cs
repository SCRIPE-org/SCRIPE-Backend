using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldScopeVisibility type.
    /// </summary>
    public partial class AddCustomFieldScopeVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IS_GLOBALLY_AVAILABLE",
                table: "CUSTOM_FIELDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IS_GLOBALLY_AVAILABLE",
                table: "CUSTOM_FIELDS");
        }
    }
}
