using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdminPasskeys_CredentialId",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.AddColumn<string>(
                name: "RpId",
                schema: "identity",
                table: "WebAuthnChallenges",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TwoFactorSecret",
                schema: "identity",
                table: "Users",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TwoFactorSecret",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RegistrationOrigin",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RpId",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.Sql(
                "EXEC(N'UPDATE [identity].[AdminPasskeys] SET [RpId] = N''admin.scripe.org'' WHERE [RpId] IS NULL;');"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminPasskeys_CredentialId",
                schema: "identity",
                table: "AdminPasskeys",
                column: "CredentialId",
                unique: true,
                filter: "\"IsDeleted\" = 0"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdminPasskeys_CredentialId",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.DropColumn(
                name: "RpId",
                schema: "identity",
                table: "WebAuthnChallenges"
            );

            migrationBuilder.DropColumn(
                name: "RegistrationOrigin",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.DropColumn(name: "RpId", schema: "identity", table: "AdminPasskeys");

            migrationBuilder.AlterColumn<string>(
                name: "TwoFactorSecret",
                schema: "identity",
                table: "Users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TwoFactorSecret",
                schema: "identity",
                table: "Admins",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AdminPasskeys_CredentialId",
                schema: "identity",
                table: "AdminPasskeys",
                column: "CredentialId",
                unique: true
            );
        }
    }
}
