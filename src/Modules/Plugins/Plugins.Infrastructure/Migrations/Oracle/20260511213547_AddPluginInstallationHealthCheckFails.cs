using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPluginInstallationHealthCheckFails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CONSECUTIVEHEALTHCHECKFAILS",
                table: "PluginInstallations",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CONSECUTIVEHEALTHCHECKFAILS",
                table: "PluginInstallations");
        }
    }
}
