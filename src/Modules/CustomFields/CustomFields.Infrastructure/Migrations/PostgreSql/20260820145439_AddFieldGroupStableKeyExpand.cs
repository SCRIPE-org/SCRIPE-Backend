using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFieldGroupStableKeyExpand type.
    /// </summary>
    public partial class AddFieldGroupStableKeyExpand : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "stable_key",
                table: "field_groups",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "stable_key",
                table: "field_groups");
        }
    }
}
