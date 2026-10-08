using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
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
                name: "validator_kind",
                table: "custom_fields",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "validator_param",
                table: "custom_fields",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "validator_kind",
                table: "custom_fields");

            migrationBuilder.DropColumn(
                name: "validator_param",
                table: "custom_fields");
        }
    }
}
