using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.AddColumn<string>(
                name: "RP_ID",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES",
                type: "VARCHAR2(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TWO_FACTOR_SECRET",
                schema: "IDENTITY",
                table: "USERS",
                type: "VARCHAR2(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TWO_FACTOR_SECRET",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(512)",
                maxLength: 512,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100,
                oldNullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "REGISTRATION_ORIGIN",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RP_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                type: "VARCHAR2(253)",
                maxLength: 253,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                column: "CREDENTIAL_ID"
            );

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IDENTITY\".\"IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID\" ON \"IDENTITY\".\"ADMIN_PASSKEYS\" (CASE WHEN \"IS_DELETED\" = 0 THEN \"CREDENTIAL_ID\" END)"
            );

            migrationBuilder.Sql(
                "UPDATE \"IDENTITY\".\"ADMIN_PASSKEYS\" SET \"RP_ID\" = 'admin.scripe.org' WHERE \"RP_ID\" IS NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DROP INDEX \"IDENTITY\".\"IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID\""
            );

            migrationBuilder.DropIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(
                name: "RP_ID",
                schema: "IDENTITY",
                table: "WEB_AUTHN_CHALLENGES"
            );

            migrationBuilder.DropColumn(
                name: "REGISTRATION_ORIGIN",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS"
            );

            migrationBuilder.DropColumn(name: "RP_ID", schema: "IDENTITY", table: "ADMIN_PASSKEYS");

            migrationBuilder.AlterColumn<string>(
                name: "TWO_FACTOR_SECRET",
                schema: "IDENTITY",
                table: "USERS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "TWO_FACTOR_SECRET",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(512)",
                oldMaxLength: 512,
                oldNullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PASSKEYS_CREDENTIAL_ID",
                schema: "IDENTITY",
                table: "ADMIN_PASSKEYS",
                column: "CREDENTIAL_ID",
                unique: true
            );
        }
    }
}
