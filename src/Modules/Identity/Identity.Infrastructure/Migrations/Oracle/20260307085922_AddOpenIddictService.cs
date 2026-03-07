using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddOpenIddictService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IDENTITYPROVIDERS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PROTOCOL = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AUTHORITY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLIENTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CLIENTSECRETENCRYPTED = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCOPES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    REDIRECTURI = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLAIMMAPPINGJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ENABLEDFORADMINS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENABLEDFORUSERS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ICONURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    BUTTONCOLOR = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    BUTTONLABEL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_IDENTITYPROVIDERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_IDENTITYPROVIDERS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OAUTHAPPLICATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPLAYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CLIENTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CLIENTSECRETHASH = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLIENTTYPE = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    REDIRECTURISJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    POSTLOGOUTREDIRECTURISJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ALLOWEDSCOPES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ALLOWEDGRANTTYPES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    REQUIRECONSENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIREPKCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGOURI = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ACCESSTOKENLIFETIMEMINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REFRESHTOKENLIFETIMEDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_OAUTHAPPLICATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OAUTHAPPLICATIONS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictApplications",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ClientId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ClientSecret = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    ClientType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    ConsentType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    JsonWebKeySet = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Permissions = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Properties = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    RedirectUris = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Requirements = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Settings = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictScopes",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Description = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Descriptions = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayName = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    DisplayNames = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Name = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Properties = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Resources = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EXTERNALLOGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROVIDERNAME = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PROVIDERKEY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IDENTITYPROVIDERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LASTUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EXTERNALLOGINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EXTERNALLOGINS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EXTERNALLOGINS_IDENTITYPROVIDERS_IDENTITYPROVIDERID",
                        column: x => x.IDENTITYPROVIDERID,
                        principalTable: "IDENTITYPROVIDERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_EXTERNALLOGINS_USERS_USERID",
                        column: x => x.USERID,
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictAuthorizations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Properties = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Scopes = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Subject = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    Type = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OpenIddictTokens",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    ApplicationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    AuthorizationId = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    ConcurrencyToken = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CreationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ExpirationDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    Payload = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    Properties = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    RedemptionDate = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ReferenceId = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Subject = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    Type = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_ADMINID",
                table: "EXTERNALLOGINS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_IDENTITYPROVIDERID",
                table: "EXTERNALLOGINS",
                column: "IDENTITYPROVIDERID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNALLOGINS",
                columns: new[] { "PROVIDERNAME", "PROVIDERKEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_USERID",
                table: "EXTERNALLOGINS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITYPROVIDERS_ENABLEDFORADMINS",
                table: "IDENTITYPROVIDERS",
                column: "ENABLEDFORADMINS");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITYPROVIDERS_ENABLEDFORUSERS",
                table: "IDENTITYPROVIDERS",
                column: "ENABLEDFORUSERS");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITYPROVIDERS_SLUG_TENANTID",
                table: "IDENTITYPROVIDERS",
                columns: new[] { "SLUG", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IDENTITYPROVIDERS_TENANTID",
                table: "IDENTITYPROVIDERS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_OAUTHAPPLICATIONS_CLIENTID",
                table: "OAUTHAPPLICATIONS",
                column: "CLIENTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OAUTHAPPLICATIONS_TENANTID",
                table: "OAUTHAPPLICATIONS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictApplications_ClientId",
                table: "OpenIddictApplications",
                column: "ClientId",
                unique: true,
                filter: "\"ClientId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
                table: "OpenIddictAuthorizations",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictScopes_Name",
                table: "OpenIddictScopes",
                column: "Name",
                unique: true,
                filter: "\"Name\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
                table: "OpenIddictTokens",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_AuthorizationId",
                table: "OpenIddictTokens",
                column: "AuthorizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ReferenceId",
                table: "OpenIddictTokens",
                column: "ReferenceId",
                unique: true,
                filter: "\"ReferenceId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EXTERNALLOGINS");

            migrationBuilder.DropTable(
                name: "OAUTHAPPLICATIONS");

            migrationBuilder.DropTable(
                name: "OpenIddictScopes");

            migrationBuilder.DropTable(
                name: "OpenIddictTokens");

            migrationBuilder.DropTable(
                name: "IDENTITYPROVIDERS");

            migrationBuilder.DropTable(
                name: "OpenIddictAuthorizations");

            migrationBuilder.DropTable(
                name: "OpenIddictApplications");
        }
    }
}
