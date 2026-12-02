using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admin_passkeys_credential_id",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.AddColumn<string>(
                name: "rp_id",
                schema: "identity",
                table: "web_authn_challenges",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "two_factor_secret",
                schema: "identity",
                table: "users",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "two_factor_secret",
                schema: "identity",
                table: "admins",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "registration_origin",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "rp_id",
                schema: "identity",
                table: "admin_passkeys",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.Sql(
                "UPDATE \"identity\".\"admin_passkeys\" SET \"rp_id\" = 'admin.scripe.org' WHERE \"rp_id\" IS NULL;"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_credential_id",
                schema: "identity",
                table: "admin_passkeys",
                column: "credential_id",
                unique: true,
                filter: "\"is_deleted\" = false"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admin_passkeys_credential_id",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(
                name: "rp_id",
                schema: "identity",
                table: "web_authn_challenges"
            );

            migrationBuilder.DropColumn(
                name: "registration_origin",
                schema: "identity",
                table: "admin_passkeys"
            );

            migrationBuilder.DropColumn(name: "rp_id", schema: "identity", table: "admin_passkeys");

            migrationBuilder.AlterColumn<string>(
                name: "two_factor_secret",
                schema: "identity",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "two_factor_secret",
                schema: "identity",
                table: "admins",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_credential_id",
                schema: "identity",
                table: "admin_passkeys",
                column: "credential_id",
                unique: true
            );
        }
    }
}
