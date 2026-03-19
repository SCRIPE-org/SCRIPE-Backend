using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCustomizationSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ALLOWADMINTHEMEOVERRIDE",
                table: "TENANTSETTINGS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ALLOWEDADMINSETTINGSJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ALLOWEDLAYOUTSJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CUSTOMFEATURESJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DASHBOARDTHEMEJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DRAFTBRANDINGJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISSAFEMODE",
                table: "TENANTSETTINGS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LOGINBRANDINGJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LOGINTEXTOVERRIDESJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PRIVACYPOLICYURL",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SETTINGSVERSION",
                table: "TENANTSETTINGS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SLOTCONFIGJSON",
                table: "TENANTSETTINGS",
                type: "CLOB",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TERMSOFSERVICEURL",
                table: "TENANTSETTINGS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ADMINSETTINGSJSON",
                table: "ADMINS",
                type: "CLOB",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LOGINTHEMES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    PREVIEWIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    THUMBNAILIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    THEMEDATAJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    THEMESCHEMAVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISFREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIREDEDITION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    USAGECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOGINTHEMES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SETTINGSAUDITLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGETYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PREVIOUSVALUEJSON = table.Column<string>(type: "CLOB", nullable: true),
                    NEWVALUEJSON = table.Column<string>(type: "CLOB", nullable: true),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SETTINGSAUDITLOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SETTINGSAUDITLOGS_ADMINS_CHANGEDBYADMINID",
                        column: x => x.CHANGEDBYADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_SETTINGSAUDITLOGS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SYSTEMSETTINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEFAULTTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LAYOUTCATALOGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SLOTREGISTRYJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SYSTEMSETTINGS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_CATEGORY",
                table: "LOGINTHEMES",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISACTIVE",
                table: "LOGINTHEMES",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_REQUIREDEDITION",
                table: "LOGINTHEMES",
                column: "REQUIREDEDITION");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_SLUG",
                table: "LOGINTHEMES",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGSAUDITLOGS_CHANGEDBYADMINID",
                table: "SETTINGSAUDITLOGS",
                column: "CHANGEDBYADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID",
                table: "SETTINGSAUDITLOGS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID_CHANGEDAT",
                table: "SETTINGSAUDITLOGS",
                columns: new[] { "TENANTID", "CHANGEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_SETTINGSAUDITLOGS_TENANTID_VERSIONNUMBER",
                table: "SETTINGSAUDITLOGS",
                columns: new[] { "TENANTID", "VERSIONNUMBER" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LOGINTHEMES");

            migrationBuilder.DropTable(
                name: "SETTINGSAUDITLOGS");

            migrationBuilder.DropTable(
                name: "SYSTEMSETTINGS");

            migrationBuilder.DropColumn(
                name: "ALLOWADMINTHEMEOVERRIDE",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "ALLOWEDADMINSETTINGSJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "ALLOWEDLAYOUTSJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "CUSTOMFEATURESJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "DASHBOARDTHEMEJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "DRAFTBRANDINGJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "ISSAFEMODE",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "LOGINBRANDINGJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "LOGINTEXTOVERRIDESJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "PRIVACYPOLICYURL",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "SETTINGSVERSION",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "SLOTCONFIGJSON",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "TERMSOFSERVICEURL",
                table: "TENANTSETTINGS");

            migrationBuilder.DropColumn(
                name: "ADMINSETTINGSJSON",
                table: "ADMINS");
        }
    }
}
