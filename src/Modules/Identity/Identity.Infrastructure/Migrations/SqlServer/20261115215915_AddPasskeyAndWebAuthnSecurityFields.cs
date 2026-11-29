using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPasskeyAndWebAuthnSecurityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Origin",
                schema: "identity",
                table: "WebAuthnChallenges",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ChallengeToken",
                schema: "identity",
                table: "WebAuthnChallenges",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "OptionsJson",
                schema: "identity",
                table: "WebAuthnChallenges",
                type: "nvarchar(max)",
                maxLength: 50000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "AllowedCidrsJson",
                schema: "identity",
                table: "PersonalAccessTokens",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Transports",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "DeviceName",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100
            );

            migrationBuilder.AlterColumn<string>(
                name: "AttestationType",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20
            );

            migrationBuilder.AddColumn<string>(
                name: "AttachmentMode",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "DeviceType",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsBackedUp",
                schema: "identity",
                table: "AdminPasskeys",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "UserHandle",
                schema: "identity",
                table: "AdminPasskeys",
                type: "varbinary(256)",
                maxLength: 256,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebAuthnChallenges_Challenge_CeremonyType",
                schema: "identity",
                table: "WebAuthnChallenges",
                columns: new[] { "Challenge", "CeremonyType" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WebAuthnChallenges_ChallengeToken",
                schema: "identity",
                table: "WebAuthnChallenges",
                column: "ChallengeToken"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebAuthnChallenges_Challenge_CeremonyType",
                schema: "identity",
                table: "WebAuthnChallenges"
            );

            migrationBuilder.DropIndex(
                name: "IX_WebAuthnChallenges_ChallengeToken",
                schema: "identity",
                table: "WebAuthnChallenges"
            );

            migrationBuilder.DropColumn(
                name: "ChallengeToken",
                schema: "identity",
                table: "WebAuthnChallenges"
            );

            migrationBuilder.DropColumn(
                name: "OptionsJson",
                schema: "identity",
                table: "WebAuthnChallenges"
            );

            migrationBuilder.DropColumn(
                name: "AllowedCidrsJson",
                schema: "identity",
                table: "PersonalAccessTokens"
            );

            migrationBuilder.DropColumn(
                name: "AttachmentMode",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.DropColumn(
                name: "DeviceType",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.DropColumn(
                name: "IsBackedUp",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.DropColumn(
                name: "UserHandle",
                schema: "identity",
                table: "AdminPasskeys"
            );

            migrationBuilder.AlterColumn<string>(
                name: "Origin",
                schema: "identity",
                table: "WebAuthnChallenges",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Transports",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "DeviceName",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200
            );

            migrationBuilder.AlterColumn<string>(
                name: "AttestationType",
                schema: "identity",
                table: "AdminPasskeys",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64
            );
        }
    }
}
