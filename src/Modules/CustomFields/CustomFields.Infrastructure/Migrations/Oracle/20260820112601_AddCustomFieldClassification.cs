using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldClassification type.
    /// </summary>
    public partial class AddCustomFieldClassification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IS_EXPORTABLE",
                table: "CUSTOM_FIELDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SENSITIVITY",
                table: "CUSTOM_FIELDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IS_EXPORTABLE",
                table: "CUSTOM_FIELDS");

            migrationBuilder.DropColumn(
                name: "SENSITIVITY",
                table: "CUSTOM_FIELDS");
        }
    }
}
