using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldReferenceTarget type.
    /// </summary>
    public partial class AddCustomFieldReferenceTarget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "REFERENCE_TARGET_ENTITY_TYPE_KEY",
                table: "CUSTOM_FIELDS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "REFERENCE_TARGET_ENTITY_TYPE_KEY",
                table: "CUSTOM_FIELDS");
        }
    }
}
