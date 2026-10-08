using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldValidator type.
    /// </summary>
    public partial class AddCustomFieldValidator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "VALIDATOR_KIND",
                table: "CUSTOM_FIELDS",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALIDATOR_PARAM",
                table: "CUSTOM_FIELDS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VALIDATOR_KIND",
                table: "CUSTOM_FIELDS");

            migrationBuilder.DropColumn(
                name: "VALIDATOR_PARAM",
                table: "CUSTOM_FIELDS");
        }
    }
}
