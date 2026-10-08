using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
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
                name: "password_reset_token_hash",
                table: "admins",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "password_reset_token_expiry",
                table: "admins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_admins_password_reset_token_hash",
                table: "admins",
                column: "password_reset_token_hash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admins_password_reset_token_hash",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "password_reset_token_expiry",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "password_reset_token_hash",
                table: "admins");
        }
    }
}
