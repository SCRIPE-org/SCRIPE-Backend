using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCurrencyValueTypeColumn type.
    /// </summary>
    public partial class AddCurrencyValueTypeColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VALUE_CURRENCY_CODE",
                table: "ENTITY_FIELD_VALUES",
                type: "VARCHAR2(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_CURRENCY_CODE",
                table: "CUSTOM_FIELD_VALUES",
                type: "VARCHAR2(3)",
                maxLength: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VALUE_CURRENCY_CODE",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_CURRENCY_CODE",
                table: "CUSTOM_FIELD_VALUES");
        }
    }
}
