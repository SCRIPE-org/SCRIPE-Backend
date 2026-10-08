using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PluginDefinitions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    TIER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEVELOPERTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MANIFESTJSON = table.Column<string>(type: "CLOB", nullable: false),
                    ICONURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCREENSHOTSJSON = table.Column<string>(type: "CLOB", nullable: true),
                    COLORHUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLORCHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
                    WORKSPACEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ASSEMBLYNAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    ENTRYPOINTTYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    BASEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    FRONTENDURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    WEBHOOKURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_PluginDefinitions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PluginVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGINDEFINITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    RELEASENOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RELEASENOTESAR = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    MANIFESTJSON = table.Column<string>(type: "CLOB", nullable: false),
                    ISLATEST = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    RELEASEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_PluginVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginVersions_PluginDefinitions_PLUGINDEFINITIONID",
                        column: x => x.PLUGINDEFINITIONID,
                        principalTable: "PluginDefinitions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginInstallations",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGINDEFINITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGINVERSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SETTINGSJSON = table.Column<string>(type: "CLOB", nullable: true),
                    INSTALLEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    INSTALLEDBYUSERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LASTHEALTHCHECKAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    HEALTHCHECKPASSING = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CONSECUTIVEHEALTHCHECKFAILS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PluginInstallations", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginDefinitions_PLUGINDEFINITIONID",
                        column: x => x.PLUGINDEFINITIONID,
                        principalTable: "PluginDefinitions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PluginInstallations_PluginVersions_PLUGINVERSIONID",
                        column: x => x.PLUGINVERSIONID,
                        principalTable: "PluginVersions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PluginApiKeys",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGININSTALLATIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEYHASH = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    KEYPREFIX = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PluginApiKeys", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginApiKeys_PluginInstallations_PLUGININSTALLATIONID",
                        column: x => x.PLUGININSTALLATIONID,
                        principalTable: "PluginInstallations",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginDataStores",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGININSTALLATIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAMESPACE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    VALUEJSON = table.Column<string>(type: "CLOB", nullable: false),
                    VALUESIZEBYTES = table.Column<long>(type: "NUMBER(19)", nullable: false),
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
                    table.PrimaryKey("PK_PluginDataStores", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginDataStores_PluginInstallations_PLUGININSTALLATIONID",
                        column: x => x.PLUGININSTALLATIONID,
                        principalTable: "PluginInstallations",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginExecutionLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGININSTALLATIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    HTTPMETHOD = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    HTTPSTATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATIONMS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    EXECUTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PluginExecutionLogs", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginExecutionLogs_PluginInstallations_PLUGININSTALLATIONID",
                        column: x => x.PLUGININSTALLATIONID,
                        principalTable: "PluginInstallations",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginPermissionGrants",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGININSTALLATIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    GRANTEDBYUSERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_PluginPermissionGrants", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginPermissionGrants_PluginInstallations_PLUGININSTALLATIONID",
                        column: x => x.PLUGININSTALLATIONID,
                        principalTable: "PluginInstallations",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PluginWebhookSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGININSTALLATIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CALLBACKURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PluginWebhookSubscriptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PluginWebhookSubscriptions_PluginInstallations_PLUGININSTALLATIONID",
                        column: x => x.PLUGININSTALLATIONID,
                        principalTable: "PluginInstallations",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_KEYHASH",
                table: "PluginApiKeys",
                column: "KEYHASH",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginApiKeys_PLUGININSTALLATIONID_TENANTID",
                table: "PluginApiKeys",
                columns: new[] { "PLUGININSTALLATIONID", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_PLUGININSTALLATIONID_NAMESPACE_KEY",
                table: "PluginDataStores",
                columns: new[] { "PLUGININSTALLATIONID", "NAMESPACE", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginDataStores_TENANTID_PLUGININSTALLATIONID",
                table: "PluginDataStores",
                columns: new[] { "TENANTID", "PLUGININSTALLATIONID" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_DEVELOPERTENANTID",
                table: "PluginDefinitions",
                column: "DEVELOPERTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_KEY",
                table: "PluginDefinitions",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_STATUS",
                table: "PluginDefinitions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_PluginDefinitions_TIER",
                table: "PluginDefinitions",
                column: "TIER");

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_PLUGININSTALLATIONID_EXECUTEDAT",
                table: "PluginExecutionLogs",
                columns: new[] { "PLUGININSTALLATIONID", "EXECUTEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginExecutionLogs_TENANTID",
                table: "PluginExecutionLogs",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_PLUGINDEFINITIONID",
                table: "PluginInstallations",
                column: "PLUGINDEFINITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_PLUGINVERSIONID",
                table: "PluginInstallations",
                column: "PLUGINVERSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_STATUS",
                table: "PluginInstallations",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_TENANTID",
                table: "PluginInstallations",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginInstallations_TENANTID_PLUGINDEFINITIONID",
                table: "PluginInstallations",
                columns: new[] { "TENANTID", "PLUGINDEFINITIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_PLUGININSTALLATIONID_PERMISSION",
                table: "PluginPermissionGrants",
                columns: new[] { "PLUGININSTALLATIONID", "PERMISSION" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginPermissionGrants_TENANTID",
                table: "PluginPermissionGrants",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_PLUGINDEFINITIONID_ISLATEST",
                table: "PluginVersions",
                columns: new[] { "PLUGINDEFINITIONID", "ISLATEST" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginVersions_PLUGINDEFINITIONID_VERSION",
                table: "PluginVersions",
                columns: new[] { "PLUGINDEFINITIONID", "VERSION" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_PLUGININSTALLATIONID_EVENTTYPE",
                table: "PluginWebhookSubscriptions",
                columns: new[] { "PLUGININSTALLATIONID", "EVENTTYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_PluginWebhookSubscriptions_TENANTID",
                table: "PluginWebhookSubscriptions",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PluginApiKeys");

            migrationBuilder.DropTable(
                name: "PluginDataStores");

            migrationBuilder.DropTable(
                name: "PluginExecutionLogs");

            migrationBuilder.DropTable(
                name: "PluginPermissionGrants");

            migrationBuilder.DropTable(
                name: "PluginWebhookSubscriptions");

            migrationBuilder.DropTable(
                name: "PluginInstallations");

            migrationBuilder.DropTable(
                name: "PluginVersions");

            migrationBuilder.DropTable(
                name: "PluginDefinitions");
        }
    }
}
