using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddIsProcessingRestricted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ISPROCESSINGRESTRICTED",
                table: "USERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISPROCESSINGRESTRICTED",
                table: "ADMINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ISPROCESSINGRESTRICTED",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "ISPROCESSINGRESTRICTED",
                table: "ADMINS");
        }
    }
}
