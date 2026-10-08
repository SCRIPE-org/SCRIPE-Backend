using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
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
                name: "ValidatorKind",
                table: "CustomFields",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValidatorParam",
                table: "CustomFields",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ValidatorKind",
                table: "CustomFields");

            migrationBuilder.DropColumn(
                name: "ValidatorParam",
                table: "CustomFields");
        }
    }
}
