using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFieldDefinitionIsActive type.
    /// </summary>
    public partial class AddFieldDefinitionIsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "IS_ACTIVE",
                table: "FIELD_DEFINITIONS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "NUMBER(1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "IS_ACTIVE",
                table: "FIELD_DEFINITIONS",
                type: "NUMBER(1)",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "NUMBER(1)",
                oldDefaultValue: true);
        }
    }
}
