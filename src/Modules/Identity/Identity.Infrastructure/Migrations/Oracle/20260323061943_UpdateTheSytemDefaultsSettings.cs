using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateTheSytemDefaultsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DASHBOARDTHEMEJSON",
                table: "SYSTEMSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTCOMPANYNAME",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTFAVICONURL",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTLOGINHEADLINE",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTLOGINSUBTITLE",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTLOGOURL",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTPRIMARYCOLOR",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTPRIVACYPOLICYURL",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTSECONDARYCOLOR",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEFAULTTERMSOFSERVICEURL",
                table: "SYSTEMSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DRAFTBRANDINGJSON",
                table: "SYSTEMSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LOGINBRANDINGJSON",
                table: "SYSTEMSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SETTINGSVERSION",
                table: "SYSTEMSETTINGS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SLOTCONFIGJSON",
                table: "SYSTEMSETTINGS",
                type: "CLOB",
                maxLength: 10000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DASHBOARDTHEMEJSON",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTCOMPANYNAME",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTFAVICONURL",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTLOGINHEADLINE",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTLOGINSUBTITLE",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTLOGOURL",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTPRIMARYCOLOR",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTPRIVACYPOLICYURL",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTSECONDARYCOLOR",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DEFAULTTERMSOFSERVICEURL",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "DRAFTBRANDINGJSON",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "LOGINBRANDINGJSON",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "SETTINGSVERSION",
                table: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "SLOTCONFIGJSON",
                table: "SYSTEMSETTINGS");
        }
    }
}
