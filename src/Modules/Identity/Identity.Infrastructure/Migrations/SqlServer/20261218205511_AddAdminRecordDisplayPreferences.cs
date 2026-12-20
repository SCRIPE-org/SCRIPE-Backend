using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAdminRecordDisplayPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecordDisplayPreferencesJson",
                schema: "identity",
                table: "AdminPreferences",
                type: "varchar(4000)",
                unicode: false,
                maxLength: 4000,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordDisplayPreferencesJson",
                schema: "identity",
                table: "AdminPreferences"
            );
        }
    }
}
