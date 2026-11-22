using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddIdentityProviderTrustIdpMfa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "CLAIM_MAPPING_JSON",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000,
                oldNullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "TRUST_IDP_MFA",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TRUST_IDP_MFA",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS"
            );

            migrationBuilder.AlterColumn<string>(
                name: "CLAIM_MAPPING_JSON",
                schema: "IDENTITY",
                table: "IDENTITY_PROVIDERS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000,
                oldNullable: true
            );
        }
    }
}
