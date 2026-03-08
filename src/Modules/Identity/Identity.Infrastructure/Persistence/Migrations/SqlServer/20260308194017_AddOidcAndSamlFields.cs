using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddOidcAndSamlFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Protocol",
                table: "OAuthApplications",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SamlAcsUrl",
                table: "OAuthApplications",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SamlSpCertificate",
                table: "OAuthApplications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SamlSpEntityId",
                table: "OAuthApplications",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AuthorizationEndpoint",
                table: "IdentityProviders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SamlCertificate",
                table: "IdentityProviders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SamlIdpEntityId",
                table: "IdentityProviders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SamlSsoUrl",
                table: "IdentityProviders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenEndpoint",
                table: "IdentityProviders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UserInformationEndpoint",
                table: "IdentityProviders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Protocol",
                table: "OAuthApplications");

            migrationBuilder.DropColumn(
                name: "SamlAcsUrl",
                table: "OAuthApplications");

            migrationBuilder.DropColumn(
                name: "SamlSpCertificate",
                table: "OAuthApplications");

            migrationBuilder.DropColumn(
                name: "SamlSpEntityId",
                table: "OAuthApplications");

            migrationBuilder.DropColumn(
                name: "AuthorizationEndpoint",
                table: "IdentityProviders");

            migrationBuilder.DropColumn(
                name: "SamlCertificate",
                table: "IdentityProviders");

            migrationBuilder.DropColumn(
                name: "SamlIdpEntityId",
                table: "IdentityProviders");

            migrationBuilder.DropColumn(
                name: "SamlSsoUrl",
                table: "IdentityProviders");

            migrationBuilder.DropColumn(
                name: "TokenEndpoint",
                table: "IdentityProviders");

            migrationBuilder.DropColumn(
                name: "UserInformationEndpoint",
                table: "IdentityProviders");
        }
    }
}
