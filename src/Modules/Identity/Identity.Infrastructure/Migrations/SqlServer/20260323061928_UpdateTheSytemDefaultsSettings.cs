using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class UpdateTheSytemDefaultsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DashboardThemeJson",
                table: "SystemSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultCompanyName",
                table: "SystemSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultFaviconUrl",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultLoginHeadline",
                table: "SystemSettings",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultLoginSubtitle",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultLogoUrl",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultPrimaryColor",
                table: "SystemSettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultPrivacyPolicyUrl",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultSecondaryColor",
                table: "SystemSettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultTermsOfServiceUrl",
                table: "SystemSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DraftBrandingJson",
                table: "SystemSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginBrandingJson",
                table: "SystemSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SettingsVersion",
                table: "SystemSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SlotConfigJson",
                table: "SystemSettings",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DashboardThemeJson",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultCompanyName",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultFaviconUrl",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultLoginHeadline",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultLoginSubtitle",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultLogoUrl",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultPrimaryColor",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultPrivacyPolicyUrl",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultSecondaryColor",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DefaultTermsOfServiceUrl",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "DraftBrandingJson",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "LoginBrandingJson",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "SettingsVersion",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "SlotConfigJson",
                table: "SystemSettings");
        }
    }
}
