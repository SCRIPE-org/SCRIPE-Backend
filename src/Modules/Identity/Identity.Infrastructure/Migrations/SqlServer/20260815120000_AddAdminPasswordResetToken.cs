using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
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
                name: "PasswordResetTokenHash",
                table: "Admins",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetTokenExpiry",
                table: "Admins",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admins_PasswordResetTokenHash",
                table: "Admins",
                column: "PasswordResetTokenHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Admins_PasswordResetTokenHash",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "PasswordResetTokenExpiry",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "PasswordResetTokenHash",
                table: "Admins");
        }
    }
}
