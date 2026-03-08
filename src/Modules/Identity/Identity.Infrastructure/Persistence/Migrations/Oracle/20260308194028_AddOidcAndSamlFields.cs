using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddOidcAndSamlFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PROTOCOL",
                table: "OAUTHAPPLICATIONS",
                type: "VARCHAR2(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SAMLACSURL",
                table: "OAUTHAPPLICATIONS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SAMLSPCERTIFICATE",
                table: "OAUTHAPPLICATIONS",
                type: "CLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SAMLSPENTITYID",
                table: "OAUTHAPPLICATIONS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AUTHORIZATIONENDPOINT",
                table: "IDENTITYPROVIDERS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SAMLCERTIFICATE",
                table: "IDENTITYPROVIDERS",
                type: "CLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SAMLIDPENTITYID",
                table: "IDENTITYPROVIDERS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SAMLSSOURL",
                table: "IDENTITYPROVIDERS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TOKENENDPOINT",
                table: "IDENTITYPROVIDERS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "USERINFORMATIONENDPOINT",
                table: "IDENTITYPROVIDERS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PROTOCOL",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropColumn(
                name: "SAMLACSURL",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropColumn(
                name: "SAMLSPCERTIFICATE",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropColumn(
                name: "SAMLSPENTITYID",
                table: "OAUTHAPPLICATIONS");

            migrationBuilder.DropColumn(
                name: "AUTHORIZATIONENDPOINT",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropColumn(
                name: "SAMLCERTIFICATE",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropColumn(
                name: "SAMLIDPENTITYID",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropColumn(
                name: "SAMLSSOURL",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropColumn(
                name: "TOKENENDPOINT",
                table: "IDENTITYPROVIDERS");

            migrationBuilder.DropColumn(
                name: "USERINFORMATIONENDPOINT",
                table: "IDENTITYPROVIDERS");
        }
    }
}
