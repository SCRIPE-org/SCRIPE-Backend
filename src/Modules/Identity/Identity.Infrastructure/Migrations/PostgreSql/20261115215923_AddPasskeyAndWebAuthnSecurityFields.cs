using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPasskeyAndWebAuthnSecurityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "origin",
                schema: "identity",
                table: "web_authn_challenges",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "challenge_token",
                schema: "identity",
                table: "web_authn_challenges",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "options_json",
                schema: "identity",
                table: "web_authn_challenges",
                type: "character varying(50000)",
                maxLength: 50000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "allowed_cidrs_json",
                schema: "identity",
                table: "personal_access_tokens",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "transports",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "device_name",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100
            );

            migrationBuilder.AlterColumn<string>(
                name: "attestation_type",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20
            );

            migrationBuilder.AddColumn<string>(
                name: "attachment_mode",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "device_type",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_backed_up",
                schema: "identity",
                table: "admin_passkeys",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "user_handle",
                schema: "identity",
                table: "admin_passkeys",
                type: "bytea",
                maxLength: 256,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_web_authn_challenges_challenge_ceremony_type",
                schema: "identity",
                table: "web_authn_challenges",
                columns: new[] { "challenge", "ceremony_type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_web_authn_challenges_challenge_token",
                schema: "identity",
                table: "web_authn_challenges",
                column: "challenge_token"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_web_authn_challenges_challenge_ceremony_type",
                schema: "identity",
                table: "web_authn_challenges"
            );

            migrationBuilder.DropIndex(
                name: "IX_web_authn_challenges_challenge_token",
                schema: "identity",
                table: "web_authn_challenges"
            );

            migrationBuilder.DropColumn(
                name: "challenge_token",
                schema: "identity",
                table: "web_authn_challenges"
            );

            migrationBuilder.DropColumn(
                name: "options_json",
                schema: "identity",
                table: "web_authn_challenges"
            );

            migrationBuilder.DropColumn(
                name: "allowed_cidrs_json",
                schema: "identity",
                table: "personal_access_tokens"
            );

            migrationBuilder.DropColumn(
                name: "attachment_mode",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(
                name: "device_type",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(
                name: "is_backed_up",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(
                name: "user_handle",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.AlterColumn<string>(
                name: "origin",
                schema: "identity",
                table: "web_authn_challenges",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(300)",
                oldMaxLength: 300,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "transports",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "device_name",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200
            );

            migrationBuilder.AlterColumn<string>(
                name: "attestation_type",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64
            );
        }
    }
}
