using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AUDITLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    HTTPMETHOD = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ENTITYTYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ENTITYID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    OLDVALUES = table.Column<string>(type: "CLOB", nullable: true),
                    NEWVALUES = table.Column<string>(type: "CLOB", nullable: true),
                    CHANGEDPROPERTIES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IPADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    USERAGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CORRELATIONID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    STATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATIONMS = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    ISSUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "CLOB", nullable: true),
                    TIMESTAMP = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    METADATA = table.Column<string>(type: "CLOB", nullable: true),
                    MODULETAG = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDITLOGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOXMESSAGES",
                columns: table => new
                {
                    EVENTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLERNAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOXMESSAGES", x => new { x.EVENTID, x.HANDLERNAME });
                });

            migrationBuilder.CreateTable(
                name: "LOGINTHEMES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    LONGDESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    AUTHORNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VERSION = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    TARGETINDUSTRY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    TAGSJSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIEWIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIEWDARKIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    THUMBNAILIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCREENSHOTSJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ACCENTCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    THEMEDATAJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    THEMESCHEMAVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISFREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRICINGTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    MINTIERLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISALSOBUYABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRICE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    PRICECURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISFEATURED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    FEATUREDUNTIL = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISNEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LIKECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USAGECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMPATIBLELAYOUTS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    HASDARKMODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HASACCESSIBILITYPRESET = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HASCONTENTBLOCKS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PUBLISHEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEPRECATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEPRECATIONNOTICE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REPLACEDBYSLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                name: "MESSAGETEMPLATES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CHANNEL = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    BODY = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: false),
                    LANGUAGE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PLACEHOLDERSCHEMA = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    DESIGNVARIABLES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    TAGS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USAGECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_MESSAGETEMPLATES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "NOTIFICATIONPREFERENCES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANNEL = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    QUIETHOURSSTART = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true),
                    QUIETHOURSEND = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATIONPREFERENCES", x => x.ID);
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
                    Permissions = table.Column<string>(type: "NCLOB", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    RedirectUris = table.Column<string>(type: "NCLOB", nullable: true),
                    Requirements = table.Column<string>(type: "NCLOB", nullable: true),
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
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Resources = table.Column<string>(type: "NCLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOXMESSAGES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURREDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSEDON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOXMESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PERMISSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ACTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTSCOPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTIONEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    REQUIREDMODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    REQUIREDFEATURE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PERMISSIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SENTEMAILLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TO = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    BODY = table.Column<string>(type: "CLOB", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SCHEDULEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    SENTBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEMPLATEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    RECIPIENTTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    RECIPIENTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    BCC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ORIGINALEMAILID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTACHMENTS = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("PK_SENTEMAILLOGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SYSTEMSETTINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEFAULTTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LAYOUTCATALOGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SLOTREGISTRYJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LOGINBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SLOTCONFIGJSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    DRAFTBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DEFAULTCOMPANYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEFAULTLOGOURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULTFAVICONURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULTLOGINHEADLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEFAULTLOGINSUBTITLE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULTPRIMARYCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    DEFAULTSECONDARYCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    DEFAULTTERMSOFSERVICEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DEFAULTPRIVACYPOLICYURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DASHBOARDTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DRAFTDASHBOARDTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    SETTINGSVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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

            migrationBuilder.CreateTable(
                name: "TENANTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PARENTTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    HIERARCHYLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HIERARCHYPATH = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ADDRESS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EDITIONNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    EDITIONENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISSUSPENDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SUSPENSIONTYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SUSPENSIONREASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TENANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTS_TENANTS_PARENTTENANTID",
                        column: x => x.PARENTTENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERNOTIFICATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    BODY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ISREAD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    READAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACTIONURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    METADATAJSON = table.Column<string>(type: "CLOB", nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERNOTIFICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WebhookSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EVENTS = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: false),
                    SECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    PREVIOUSSECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    PREVIOUSSECRETEXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAXRETRIES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONSECUTIVEFAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXCONSECUTIVEFAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LASTDELIVERYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTDELIVERYSTATUS = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    TOTALDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    SUCCESSFULDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    FAILEDDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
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
                    table.PrimaryKey("PK_WebhookSubscriptions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WORKSPACES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ICON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    ISENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    COLORHUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLORCHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false, defaultValue: "Admin"),
                    CONTEXTSCOPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false, defaultValue: "Both"),
                    FEATUREFLAG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    HOMEROUTE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PLATFORMHOMEROUTE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REQUIREDPERMISSION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_WORKSPACES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "LOGINTHEMEPURCHASES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGINTHEMEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURCHASEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAIDAMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    TRANSACTIONREF = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PURCHASEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISREFUNDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_LOGINTHEMEPURCHASES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LOGINTHEMEPURCHASES_LOGINTHEMES_LOGINTHEMEID",
                        column: x => x.LOGINTHEMEID,
                        principalTable: "LOGINTHEMES",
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
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
                    Scopes = table.Column<string>(type: "NCLOB", nullable: true),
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
                name: "ADMINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRSTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PHONENUMBER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PASSWORDHASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISSUPERADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISPROTECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISLASTSUPERADMININTENANT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DEACTIVATIONREASON = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    ISACCOUNTACTIVATED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    MUSTCHANGEPASSWORD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ACCOUNTSETUPTOKENHASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ACCOUNTSETUPTOKENEXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAGICLINKTOKENHASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    MAGICLINKTOKENEXPIRY = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTLOGINAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILEDLOGINATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUTEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PASSWORDLASTCHANGED = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PROFILEIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USERNAMELASTCHANGED = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISTWOFACTORENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    TWOFACTORSECRET = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    BACKUPCODESJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    LASTTWOFACTORCODEUSED = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTTWOFACTORCODEUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ADMINSETTINGSJSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    ISPROCESSINGRESTRICTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ADMINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "DASHBOARDPRESETS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    THEMEDATAJSON = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: true),
                    ACCENTCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    PREVIEWIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TAGSJSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_DASHBOARDPRESETS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DASHBOARDPRESETS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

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
                    AUTHORIZATIONENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TOKENENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USERINFORMATIONENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CLIENTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CLIENTSECRETENCRYPTED = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCOPES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    REDIRECTURI = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAMLIDPENTITYID = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAMLSSOURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAMLCERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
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
                    PROTOCOL = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SAMLSPENTITYID = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAMLACSURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SAMLSPCERTIFICATE = table.Column<string>(type: "CLOB", nullable: true),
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
                name: "ROLES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTIONEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISPERMISSIONLOCKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISTENANTSUPERADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDEFAULTROLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLES_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TENANTDOMAINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOMAIN = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    ISPRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VERIFICATIONTOKEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VERIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANTDOMAINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTDOMAINS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANTPERMISSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNEDBY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_TENANTPERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTPERMISSIONS_PERMISSIONS_PERMISSIONID",
                        column: x => x.PERMISSIONID,
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANTPERMISSIONS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANTSETTINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MAXADMINS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXROLES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXSUBTENANTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORDMINLENGTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PASSWORDREQUIREUPPERCASE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORDREQUIRENUMBER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORDREQUIRESPECIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PASSWORDEXPIRYDAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    LOGINLOCKOUTTHRESHOLD = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOGINLOCKOUTMINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUIRE2FA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    AUDITRETENTIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AUDITENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOGOURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PRIMARYCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    COMPANYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    SECONDARYCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    FAVICONURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    LOGINHEADLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    LOGINSUBTITLE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IDENTITYPROVIDERMODE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    LOGINBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DASHBOARDTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    DRAFTDASHBOARDTHEMEJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    ALLOWEDLAYOUTSJSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    ALLOWADMINTHEMEOVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWEDADMINSETTINGSJSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    DRAFTBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    LOGINTEXTOVERRIDESJSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    CUSTOMFEATURESJSON = table.Column<string>(type: "CLOB", maxLength: 5000, nullable: true),
                    SLOTCONFIGJSON = table.Column<string>(type: "CLOB", maxLength: 10000, nullable: true),
                    AUTHPAGESBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 15000, nullable: true),
                    DRAFTAUTHPAGESBRANDINGJSON = table.Column<string>(type: "CLOB", maxLength: 15000, nullable: true),
                    TERMSOFSERVICEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PRIVACYPOLICYURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SETTINGSVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSAFEMODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TENANTSETTINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTSETTINGS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTIONEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_USERGROUPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERGROUPS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRSTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    MIDDLENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    BIRTHDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    NATIONALID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GENDER = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    IMAGEPATH = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    COUNTRY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    GOVERNMENT = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    CITY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PHONENUMBER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PASSWORDHASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PROVIDERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISEMAILVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISPHONEVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LASTLOGINAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILEDLOGINATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUTEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TWOFACTORSECRET = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISTWOFACTORENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    BACKUPCODESJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    LASTTWOFACTORCODEUSED = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTTWOFACTORCODEUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISPROCESSINGRESTRICTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_USERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebhookDeliveryLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTDELIVERYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PAYLOADJSON = table.Column<string>(type: "CLOB", nullable: false),
                    REQUESTURL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    REQUESTHEADERS = table.Column<string>(type: "CLOB", nullable: true),
                    HTTPSTATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSEBODY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: true),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEXTRETRYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAXATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ATTEMPTNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LATENCYMS = table.Column<double>(type: "BINARY_DOUBLE", nullable: false),
                    ISSUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookDeliveryLogs", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_SUBSCRIPTIONID",
                        column: x => x.SUBSCRIPTIONID,
                        principalTable: "WebhookSubscriptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MENUITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    HREF = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ICON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PARENTMENUITEMID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TENANTSCOPEJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    REQUIRESPLATFORMCONTEXT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIRESTENANTCONTEXT = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    FEATUREFLAG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    WORKSPACEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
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
                    table.PrimaryKey("PK_MENUITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MENUITEMS_MENUITEMS_PARENTMENUITEMID",
                        column: x => x.PARENTMENUITEMID,
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MENUITEMS_WORKSPACES_WORKSPACEID",
                        column: x => x.WORKSPACEID,
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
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
                    Payload = table.Column<string>(type: "NCLOB", nullable: true),
                    Properties = table.Column<string>(type: "NCLOB", nullable: true),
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

            migrationBuilder.CreateTable(
                name: "ADMINPASSKEYS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREDENTIALID = table.Column<string>(type: "VARCHAR2(1024)", maxLength: 1024, nullable: false),
                    PUBLICKEY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    SIGNATURECOUNTER = table.Column<long>(type: "NUMBER(10)", nullable: false),
                    AAGUID = table.Column<string>(type: "VARCHAR2(36)", maxLength: 36, nullable: true),
                    DEVICENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ATTESTATIONTYPE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    TRANSPORTS = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDISCOVERABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ADMINPASSKEYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINPASSKEYS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINWORKSPACEPINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORKSPACEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PINNEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMINWORKSPACEPINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINWORKSPACEPINS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINWORKSPACEPINS_WORKSPACES_WORKSPACEID",
                        column: x => x.WORKSPACEID,
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QRLOGINSESSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSIONTOKEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    INITIATORIP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    INITIATORUSERAGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    APPROVEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPROVEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ACCESSTOKEN = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    REFRESHTOKENVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TOKENEXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QRLOGINSESSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_QRLOGINSESSIONS_ADMINS_APPROVEDBYADMINID",
                        column: x => x.APPROVEDBYADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SETTINGSAUDITLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                name: "TENANTTHEMEFAVORITES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGINTHEMEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FAVORITEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANTTHEMEFAVORITES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTTHEMEFAVORITES_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_TENANTTHEMEFAVORITES_LOGINTHEMES_LOGINTHEMEID",
                        column: x => x.LOGINTHEMEID,
                        principalTable: "LOGINTHEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANTTHEMEFAVORITES_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "THEMEAPPLYLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGINTHEMEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    THEMESLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    APPLIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PREVIOUSTHEMESLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    WASPUBLISHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MERGEMODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_THEMEAPPLYLOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_THEMEAPPLYLOGS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_THEMEAPPLYLOGS_LOGINTHEMES_LOGINTHEMEID",
                        column: x => x.LOGINTHEMEID,
                        principalTable: "LOGINTHEMES",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_THEMEAPPLYLOGS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WEBAUTHNCHALLENGES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHALLENGE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CEREMONYTYPE = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISUSED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ORIGIN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WEBAUTHNCHALLENGES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WEBAUTHNCHALLENGES_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINROLES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INHERITTOCHILDREN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ASSIGNEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ADMINROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINROLES_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINROLES_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINROLES_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ROLEPERMISSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPEOVERRIDE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    RESTRICTEDFIELDSJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_ROLEPERMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLEPERMISSIONS_PERMISSIONS_PERMISSIONID",
                        column: x => x.PERMISSIONID,
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLEPERMISSIONS_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINUSERGROUPS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERGROUPID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_ADMINUSERGROUPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINUSERGROUPS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINUSERGROUPS_USERGROUPS_USERGROUPID",
                        column: x => x.USERGROUPID,
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPRESTRICTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERGROUPID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSIONCODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    RESTRICTEDFIELDSJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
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
                    table.PrimaryKey("PK_USERGROUPRESTRICTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERGROUPRESTRICTIONS_USERGROUPS_USERGROUPID",
                        column: x => x.USERGROUPID,
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPROLES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERGROUPID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_USERGROUPROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USERGROUPROLES_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USERGROUPROLES_USERGROUPS_USERGROUPID",
                        column: x => x.USERGROUPID,
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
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
                name: "OTPCODES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    PURPOSE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISUSED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OTPCODES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OTPCODES_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OTPCODES_USERS_USERID",
                        column: x => x.USERID,
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "REFRESHTOKENS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IMPERSONATORADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TOKEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVOKEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REPLACEDBYTOKEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    REVOKEDREASON = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DEVICEINFO = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IPADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_REFRESHTOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_REFRESHTOKENS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_REFRESHTOKENS_USERS_USERID",
                        column: x => x.USERID,
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLEMENUITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENUITEMID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ISVISIBLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ROLEMENUITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLEMENUITEMS_MENUITEMS_MENUITEMID",
                        column: x => x.MENUITEMID,
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLEMENUITEMS_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANTMENUOVERRIDES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENUITEMID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    NAMEENOVERRIDE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NAMEAROVERRIDE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ORDEROVERRIDE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PARENTMENUITEMIDOVERRIDE = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISHIDDEN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TENANTMENUOVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTMENUOVERRIDES_MENUITEMS_MENUITEMID",
                        column: x => x.MENUITEMID,
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINPASSKEYS_ADMINID",
                table: "ADMINPASSKEYS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINPASSKEYS_CREDENTIALID",
                table: "ADMINPASSKEYS",
                column: "CREDENTIALID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ADMINID",
                table: "ADMINROLES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ADMINID_ROLEID_TENANTID",
                table: "ADMINROLES",
                columns: new[] { "ADMINID", "ROLEID", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_EXPIRESAT",
                table: "ADMINROLES",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ISDELETED",
                table: "ADMINROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ROLEID",
                table: "ADMINROLES",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_TENANTID",
                table: "ADMINROLES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ACCOUNTSETUPTOKENHASH",
                table: "ADMINS",
                column: "ACCOUNTSETUPTOKENHASH");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_EMAIL",
                table: "ADMINS",
                column: "EMAIL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ISACTIVE",
                table: "ADMINS",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ISDELETED",
                table: "ADMINS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_MAGICLINKTOKENHASH",
                table: "ADMINS",
                column: "MAGICLINKTOKENHASH");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID",
                table: "ADMINS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID_EMAIL",
                table: "ADMINS",
                columns: new[] { "TENANTID", "EMAIL" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID_ISACTIVE_ISDELETED",
                table: "ADMINS",
                columns: new[] { "TENANTID", "ISACTIVE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_USERNAME",
                table: "ADMINS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID",
                table: "ADMINUSERGROUPS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID_USERGROUPID",
                table: "ADMINUSERGROUPS",
                columns: new[] { "ADMINID", "USERGROUPID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ISDELETED",
                table: "ADMINUSERGROUPS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_USERGROUPID",
                table: "ADMINUSERGROUPS",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "TENANTID", "WORKSPACEID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                column: "WORKSPACEID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_CORRELATIONID",
                table: "AUDITLOGS",
                column: "CORRELATIONID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_ENDPOINT_TIMESTAMP",
                table: "AUDITLOGS",
                columns: new[] { "ENDPOINT", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_EVENTTYPE",
                table: "AUDITLOGS",
                column: "EVENTTYPE");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_EVENTTYPE_TIMESTAMP",
                table: "AUDITLOGS",
                columns: new[] { "EVENTTYPE", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TENANTID",
                table: "AUDITLOGS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TENANTID_TIMESTAMP",
                table: "AUDITLOGS",
                columns: new[] { "TENANTID", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TIMESTAMP",
                table: "AUDITLOGS",
                column: "TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_USERID",
                table: "AUDITLOGS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_CATEGORY",
                table: "DASHBOARDPRESETS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_ISDELETED",
                table: "DASHBOARDPRESETS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_ISSYSTEM",
                table: "DASHBOARDPRESETS",
                column: "ISSYSTEM");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_SLUG",
                table: "DASHBOARDPRESETS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID",
                table: "DASHBOARDPRESETS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID_ISDELETED_ISACTIVE",
                table: "DASHBOARDPRESETS",
                columns: new[] { "TENANTID", "ISDELETED", "ISACTIVE" });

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
                name: "IX_InboxMessages_ProcessedOn",
                table: "INBOXMESSAGES",
                column: "PROCESSEDON");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES",
                column: "LOGINTHEMEID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID",
                table: "LOGINTHEMEPURCHASES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES",
                columns: new[] { "TENANTID", "LOGINTHEMEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_CATEGORY",
                table: "LOGINTHEMES",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISACTIVE",
                table: "LOGINTHEMES",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_LIKECOUNT",
                table: "LOGINTHEMES",
                columns: new[] { "ISACTIVE", "LIKECOUNT" });

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_USAGECOUNT",
                table: "LOGINTHEMES",
                columns: new[] { "ISACTIVE", "USAGECOUNT" });

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISFEATURED",
                table: "LOGINTHEMES",
                column: "ISFEATURED");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_ISNEW",
                table: "LOGINTHEMES",
                column: "ISNEW");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_MINTIERLEVEL",
                table: "LOGINTHEMES",
                column: "MINTIERLEVEL");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_PRICINGTYPE",
                table: "LOGINTHEMES",
                column: "PRICINGTYPE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_SLUG",
                table: "LOGINTHEMES",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_TARGETINDUSTRY",
                table: "LOGINTHEMES",
                column: "TARGETINDUSTRY");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_ISDELETED",
                table: "MENUITEMS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_PARENTMENUITEMID",
                table: "MENUITEMS",
                column: "PARENTMENUITEMID");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_SLUG",
                table: "MENUITEMS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_WORKSPACEID",
                table: "MENUITEMS",
                column: "WORKSPACEID");

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGETEMPLATES_KEY_LANGUAGE_TENANTID",
                table: "MESSAGETEMPLATES",
                columns: new[] { "KEY", "LANGUAGE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATIONPREFERENCES_USERID_CHANNEL_CATEGORY",
                table: "NOTIFICATIONPREFERENCES",
                columns: new[] { "USERID", "CHANNEL", "CATEGORY" },
                unique: true);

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

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_ADMINID",
                table: "OTPCODES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_EMAIL_PURPOSE_EXPIRESAT",
                table: "OTPCODES",
                columns: new[] { "EMAIL", "PURPOSE", "EXPIRESAT" });

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_EXPIRESAT",
                table: "OTPCODES",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_USERID",
                table: "OTPCODES",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_ProcessedOn",
                table: "OUTBOXMESSAGES",
                column: "PROCESSEDON");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_CATEGORY",
                table: "PERMISSIONS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIREDFEATURE",
                table: "PERMISSIONS",
                column: "REQUIREDFEATURE");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_REQUIREDMODULE",
                table: "PERMISSIONS",
                column: "REQUIREDMODULE");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_RESOURCE_ACTION",
                table: "PERMISSIONS",
                columns: new[] { "RESOURCE", "ACTION" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QRLOGINSESSIONS_APPROVEDBYADMINID",
                table: "QRLOGINSESSIONS",
                column: "APPROVEDBYADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_QRLOGINSESSIONS_EXPIRESAT",
                table: "QRLOGINSESSIONS",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_QRLOGINSESSIONS_SESSIONTOKEN",
                table: "QRLOGINSESSIONS",
                column: "SESSIONTOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QRLOGINSESSIONS_STATUS",
                table: "QRLOGINSESSIONS",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_ADMINID",
                table: "REFRESHTOKENS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_EXPIRESAT",
                table: "REFRESHTOKENS",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_TOKEN",
                table: "REFRESHTOKENS",
                column: "TOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_USERID",
                table: "REFRESHTOKENS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_MENUITEMID",
                table: "ROLEMENUITEMS",
                column: "MENUITEMID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_ROLEID",
                table: "ROLEMENUITEMS",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_ROLEID_MENUITEMID",
                table: "ROLEMENUITEMS",
                columns: new[] { "ROLEID", "MENUITEMID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_ISDELETED",
                table: "ROLEPERMISSIONS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_PERMISSIONID",
                table: "ROLEPERMISSIONS",
                column: "PERMISSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_ROLEID_PERMISSIONID",
                table: "ROLEPERMISSIONS",
                columns: new[] { "ROLEID", "PERMISSIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANTID",
                table: "ROLES",
                columns: new[] { "CODE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_ISDELETED",
                table: "ROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANTID",
                table: "ROLES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANTID_ISDELETED",
                table: "ROLES",
                columns: new[] { "TENANTID", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_CREATEDAT",
                table: "SENTEMAILLOGS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_SENTBYADMINID",
                table: "SENTEMAILLOGS",
                column: "SENTBYADMINID");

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

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_DOMAIN",
                table: "TENANTDOMAINS",
                column: "DOMAIN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_TENANTID",
                table: "TENANTDOMAINS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_TENANTID_ISPRIMARY",
                table: "TENANTDOMAINS",
                columns: new[] { "TENANTID", "ISPRIMARY" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_ADMINID",
                table: "TENANTMENUOVERRIDES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_MENUITEMID_TENANTID_ADMINID",
                table: "TENANTMENUOVERRIDES",
                columns: new[] { "MENUITEMID", "TENANTID", "ADMINID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL AND \"ADMINID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_SCOPE",
                table: "TENANTMENUOVERRIDES",
                column: "SCOPE");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_TENANTID",
                table: "TENANTMENUOVERRIDES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_PERMISSIONID",
                table: "TENANTPERMISSIONS",
                column: "PERMISSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID",
                table: "TENANTPERMISSIONS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID_PERMISSIONID",
                table: "TENANTPERMISSIONS",
                columns: new[] { "TENANTID", "PERMISSIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_CODE",
                table: "TENANTS",
                column: "CODE",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_HIERARCHYPATH",
                table: "TENANTS",
                column: "HIERARCHYPATH");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED",
                table: "TENANTS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED_HIERARCHYPATH",
                table: "TENANTS",
                columns: new[] { "ISDELETED", "HIERARCHYPATH" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED_PARENTTENANTID",
                table: "TENANTS",
                columns: new[] { "ISDELETED", "PARENTTENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_PARENTTENANTID",
                table: "TENANTS",
                column: "PARENTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTSETTINGS_TENANTID",
                table: "TENANTSETTINGS",
                column: "TENANTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTTHEMEFAVORITES_ADMINID",
                table: "TENANTTHEMEFAVORITES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTTHEMEFAVORITES_ADMINID_LOGINTHEMEID",
                table: "TENANTTHEMEFAVORITES",
                columns: new[] { "ADMINID", "LOGINTHEMEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTTHEMEFAVORITES_LOGINTHEMEID",
                table: "TENANTTHEMEFAVORITES",
                column: "LOGINTHEMEID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTTHEMEFAVORITES_TENANTID",
                table: "TENANTTHEMEFAVORITES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_THEMEAPPLYLOGS_ADMINID",
                table: "THEMEAPPLYLOGS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_THEMEAPPLYLOGS_LOGINTHEMEID",
                table: "THEMEAPPLYLOGS",
                column: "LOGINTHEMEID");

            migrationBuilder.CreateIndex(
                name: "IX_THEMEAPPLYLOGS_TENANTID",
                table: "THEMEAPPLYLOGS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_THEMEAPPLYLOGS_TENANTID_APPLIEDAT",
                table: "THEMEAPPLYLOGS",
                columns: new[] { "TENANTID", "APPLIEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_THEMEAPPLYLOGS_THEMESLUG",
                table: "THEMEAPPLYLOGS",
                column: "THEMESLUG");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPRESTRICTIONS_ISDELETED",
                table: "USERGROUPRESTRICTIONS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPRESTRICTIONS_USERGROUPID",
                table: "USERGROUPRESTRICTIONS",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_ISDELETED",
                table: "USERGROUPROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_ROLEID",
                table: "USERGROUPROLES",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_USERGROUPID",
                table: "USERGROUPROLES",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_USERGROUPID_ROLEID",
                table: "USERGROUPROLES",
                columns: new[] { "USERGROUPID", "ROLEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_ISACTIVE",
                table: "USERGROUPS",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_ISDELETED",
                table: "USERGROUPS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_TENANTID",
                table: "USERGROUPS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_TENANTID_CODE",
                table: "USERGROUPS",
                columns: new[] { "TENANTID", "CODE" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERNOTIFICATIONS_CREATEDAT",
                table: "USERNOTIFICATIONS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_USERNOTIFICATIONS_USERID_ISREAD_CREATEDAT",
                table: "USERNOTIFICATIONS",
                columns: new[] { "USERID", "ISREAD", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_EMAIL",
                table: "USERS",
                column: "EMAIL",
                unique: true,
                filter: "\"EMAIL\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_ISDELETED",
                table: "USERS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_PHONENUMBER",
                table: "USERS",
                column: "PHONENUMBER");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANTID",
                table: "USERS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANTID_ISACTIVE_ISDELETED",
                table: "USERS",
                columns: new[] { "TENANTID", "ISACTIVE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USERNAME",
                table: "USERS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WEBAUTHNCHALLENGES_ADMINID_CEREMONYTYPE",
                table: "WEBAUTHNCHALLENGES",
                columns: new[] { "ADMINID", "CEREMONYTYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBAUTHNCHALLENGES_EXPIRESAT",
                table: "WEBAUTHNCHALLENGES",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_CREATEDAT",
                table: "WebhookDeliveryLogs",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EVENTDELIVERYID",
                table: "WebhookDeliveryLogs",
                column: "EVENTDELIVERYID");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_EVENTTENANTID",
                table: "WebhookDeliveryLogs",
                column: "EVENTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_ISSUCCESS",
                table: "WebhookDeliveryLogs",
                column: "ISSUCCESS");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT",
                table: "WebhookDeliveryLogs",
                columns: new[] { "STATUS", "NEXTRETRYAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs",
                column: "SUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT",
                table: "WebhookDeliveryLogs",
                columns: new[] { "SUBSCRIPTIONID", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE",
                table: "WebhookSubscriptions",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE_TENANTID",
                table: "WebhookSubscriptions",
                columns: new[] { "ISACTIVE", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISDELETED",
                table: "WebhookSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_TENANTID",
                table: "WebhookSubscriptions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_ISDELETED",
                table: "WORKSPACES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_ISENABLED",
                table: "WORKSPACES",
                column: "ISENABLED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_KEY",
                table: "WORKSPACES",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_SORTORDER",
                table: "WORKSPACES",
                column: "SORTORDER");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMINPASSKEYS");

            migrationBuilder.DropTable(
                name: "ADMINROLES");

            migrationBuilder.DropTable(
                name: "ADMINUSERGROUPS");

            migrationBuilder.DropTable(
                name: "ADMINWORKSPACEPINS");

            migrationBuilder.DropTable(
                name: "AUDITLOGS");

            migrationBuilder.DropTable(
                name: "DASHBOARDPRESETS");

            migrationBuilder.DropTable(
                name: "EXTERNALLOGINS");

            migrationBuilder.DropTable(
                name: "INBOXMESSAGES");

            migrationBuilder.DropTable(
                name: "LOGINTHEMEPURCHASES");

            migrationBuilder.DropTable(
                name: "MESSAGETEMPLATES");

            migrationBuilder.DropTable(
                name: "NOTIFICATIONPREFERENCES");

            migrationBuilder.DropTable(
                name: "OAUTHAPPLICATIONS");

            migrationBuilder.DropTable(
                name: "OpenIddictScopes");

            migrationBuilder.DropTable(
                name: "OpenIddictTokens");

            migrationBuilder.DropTable(
                name: "OTPCODES");

            migrationBuilder.DropTable(
                name: "OUTBOXMESSAGES");

            migrationBuilder.DropTable(
                name: "QRLOGINSESSIONS");

            migrationBuilder.DropTable(
                name: "REFRESHTOKENS");

            migrationBuilder.DropTable(
                name: "ROLEMENUITEMS");

            migrationBuilder.DropTable(
                name: "ROLEPERMISSIONS");

            migrationBuilder.DropTable(
                name: "SENTEMAILLOGS");

            migrationBuilder.DropTable(
                name: "SETTINGSAUDITLOGS");

            migrationBuilder.DropTable(
                name: "SYSTEMSETTINGS");

            migrationBuilder.DropTable(
                name: "TENANTDOMAINS");

            migrationBuilder.DropTable(
                name: "TENANTMENUOVERRIDES");

            migrationBuilder.DropTable(
                name: "TENANTPERMISSIONS");

            migrationBuilder.DropTable(
                name: "TENANTSETTINGS");

            migrationBuilder.DropTable(
                name: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropTable(
                name: "THEMEAPPLYLOGS");

            migrationBuilder.DropTable(
                name: "USERGROUPRESTRICTIONS");

            migrationBuilder.DropTable(
                name: "USERGROUPROLES");

            migrationBuilder.DropTable(
                name: "USERNOTIFICATIONS");

            migrationBuilder.DropTable(
                name: "WEBAUTHNCHALLENGES");

            migrationBuilder.DropTable(
                name: "WebhookDeliveryLogs");

            migrationBuilder.DropTable(
                name: "IDENTITYPROVIDERS");

            migrationBuilder.DropTable(
                name: "OpenIddictAuthorizations");

            migrationBuilder.DropTable(
                name: "USERS");

            migrationBuilder.DropTable(
                name: "MENUITEMS");

            migrationBuilder.DropTable(
                name: "PERMISSIONS");

            migrationBuilder.DropTable(
                name: "LOGINTHEMES");

            migrationBuilder.DropTable(
                name: "ROLES");

            migrationBuilder.DropTable(
                name: "USERGROUPS");

            migrationBuilder.DropTable(
                name: "ADMINS");

            migrationBuilder.DropTable(
                name: "WebhookSubscriptions");

            migrationBuilder.DropTable(
                name: "OpenIddictApplications");

            migrationBuilder.DropTable(
                name: "WORKSPACES");

            migrationBuilder.DropTable(
                name: "TENANTS");
        }
    }
}
