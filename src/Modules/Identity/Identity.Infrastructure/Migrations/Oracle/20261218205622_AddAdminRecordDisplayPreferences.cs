using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAdminRecordDisplayPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RECORD_DISPLAY_PREFERENCES_JSON",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES",
                type: "VARCHAR2(4000)",
                unicode: false,
                maxLength: 4000,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RECORD_DISPLAY_PREFERENCES_JSON",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES"
            );
        }
    }
}
