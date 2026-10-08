using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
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
                name: "ValueCurrencyCode",
                table: "EntityFieldValues",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueCurrencyCode",
                table: "CustomFieldValues",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ValueCurrencyCode",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueCurrencyCode",
                table: "CustomFieldValues");
        }
    }
}
