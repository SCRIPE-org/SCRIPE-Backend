using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPasskeyAndWebAuthnSecurityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ORIGIN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "CHALLENGE_TOKEN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "OPTIONS_JSON",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                type: "CLOB",
                maxLength: 50000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ALLOWED_CIDRS_JSON",
                schema: "identity",
                table: "PERSONAL_ACCESS_TOKENS",
                type: "VARCHAR2(2048)",
                maxLength: 2048,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TRANSPORTS",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "DEVICE_NAME",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100
            );

            migrationBuilder.AlterColumn<string>(
                name: "ATTESTATION_TYPE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(20)",
                oldMaxLength: 20
            );

            migrationBuilder.AddColumn<string>(
                name: "ATTACHMENT_MODE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "DEVICE_TYPE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_BACKED_UP",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "USER_HANDLE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "RAW(256)",
                maxLength: 256,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_CEREMONY_TYPE",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                columns: new[] { "CHALLENGE", "CEREMONY_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_TOKEN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                column: "CHALLENGE_TOKEN"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_CEREMONY_TYPE",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES"
            );

            migrationBuilder.DropIndex(
                name: "IX_WEB_AUTHN_CHALLENGES_CHALLENGE_TOKEN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES"
            );

            migrationBuilder.DropColumn(
                name: "CHALLENGE_TOKEN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES"
            );

            migrationBuilder.DropColumn(
                name: "OPTIONS_JSON",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES"
            );

            migrationBuilder.DropColumn(
                name: "ALLOWED_CIDRS_JSON",
                schema: "identity",
                table: "PERSONAL_ACCESS_TOKENS"
            );

            migrationBuilder.DropColumn(
                name: "ATTACHMENT_MODE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(
                name: "DEVICE_TYPE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(
                name: "IS_BACKED_UP",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(
                name: "USER_HANDLE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.AlterColumn<string>(
                name: "ORIGIN",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(300)",
                oldMaxLength: 300,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TRANSPORTS",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "DEVICE_NAME",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200
            );

            migrationBuilder.AlterColumn<string>(
                name: "ATTESTATION_TYPE",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(64)",
                oldMaxLength: 64
            );
        }
    }
}
