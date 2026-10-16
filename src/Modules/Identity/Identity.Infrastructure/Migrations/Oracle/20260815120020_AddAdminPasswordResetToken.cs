using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddAdminPasswordResetToken type.
    /// </summary>
    public partial class AddAdminPasswordResetToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PASSWORD_RESET_TOKEN_HASH",
                table: "ADMINS",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PASSWORD_RESET_TOKEN_EXPIRY",
                table: "ADMINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_PASSWORD_RESET_TOKEN_HASH",
                table: "ADMINS",
                column: "PASSWORD_RESET_TOKEN_HASH");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINS_PASSWORD_RESET_TOKEN_HASH",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "PASSWORD_RESET_TOKEN_EXPIRY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "PASSWORD_RESET_TOKEN_HASH",
                table: "ADMINS");
        }
    }
}
