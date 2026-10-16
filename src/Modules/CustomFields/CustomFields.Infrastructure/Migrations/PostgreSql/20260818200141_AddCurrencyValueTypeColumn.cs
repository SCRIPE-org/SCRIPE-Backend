using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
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
                name: "value_currency_code",
                table: "entity_field_values",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_currency_code",
                table: "custom_field_values",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "value_currency_code",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_currency_code",
                table: "custom_field_values");
        }
    }
}
