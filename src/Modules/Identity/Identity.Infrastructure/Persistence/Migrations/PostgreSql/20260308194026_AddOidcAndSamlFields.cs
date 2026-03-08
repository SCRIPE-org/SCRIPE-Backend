using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddOidcAndSamlFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "protocol",
                table: "o_auth_applications",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "saml_acs_url",
                table: "o_auth_applications",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "saml_sp_certificate",
                table: "o_auth_applications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "saml_sp_entity_id",
                table: "o_auth_applications",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "authorization_endpoint",
                table: "identity_providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "saml_certificate",
                table: "identity_providers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "saml_idp_entity_id",
                table: "identity_providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "saml_sso_url",
                table: "identity_providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "token_endpoint",
                table: "identity_providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "user_information_endpoint",
                table: "identity_providers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "protocol",
                table: "o_auth_applications");

            migrationBuilder.DropColumn(
                name: "saml_acs_url",
                table: "o_auth_applications");

            migrationBuilder.DropColumn(
                name: "saml_sp_certificate",
                table: "o_auth_applications");

            migrationBuilder.DropColumn(
                name: "saml_sp_entity_id",
                table: "o_auth_applications");

            migrationBuilder.DropColumn(
                name: "authorization_endpoint",
                table: "identity_providers");

            migrationBuilder.DropColumn(
                name: "saml_certificate",
                table: "identity_providers");

            migrationBuilder.DropColumn(
                name: "saml_idp_entity_id",
                table: "identity_providers");

            migrationBuilder.DropColumn(
                name: "saml_sso_url",
                table: "identity_providers");

            migrationBuilder.DropColumn(
                name: "token_endpoint",
                table: "identity_providers");

            migrationBuilder.DropColumn(
                name: "user_information_endpoint",
                table: "identity_providers");
        }
    }
}
