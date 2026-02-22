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
            migrationBuilder.EnsureSchema(
                name: "CQRS");

            migrationBuilder.CreateTable(
                name: "AUDITLOGS",
                schema: "CQRS",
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
                    METADATA = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDITLOGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "MENUITEMS",
                schema: "CQRS",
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
                    FEATUREFLAG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                        principalSchema: "CQRS",
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MESSAGETEMPLATES",
                schema: "CQRS",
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
                schema: "CQRS",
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
                name: "PERMISSIONS",
                schema: "CQRS",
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
                schema: "CQRS",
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
                name: "TENANTS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERNOTIFICATIONS",
                schema: "CQRS",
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
                schema: "CQRS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INCLUDECHILDREN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EVENTS = table.Column<string>(type: "NCLOB", nullable: false),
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
                name: "TENANTMENUOVERRIDES",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINS",
                schema: "CQRS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIRSTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PHONENUMBER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    USERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PASSWORDHASH = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISSUPERADMIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISPROTECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISLASTSUPERADMININTENANT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "ROLES",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TENANTPERMISSIONS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANTPERMISSIONS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANTSETTINGS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                schema: "CQRS",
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
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TWOFACTORSECRET = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISTWOFACTORENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    BACKUPCODESJSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    LASTTWOFACTORCODEUSED = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LASTTWOFACTORCODEUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebhookDeliveryLogs",
                schema: "CQRS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PAYLOADJSON = table.Column<string>(type: "CLOB", nullable: false),
                    REQUESTURL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    REQUESTHEADERS = table.Column<string>(type: "CLOB", nullable: true),
                    HTTPSTATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSEBODY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: true),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                        principalSchema: "CQRS",
                        principalTable: "WebhookSubscriptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINROLES",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINROLES_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalSchema: "CQRS",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINROLES_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalSchema: "CQRS",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ROLEMENUITEMS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "MENUITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLEMENUITEMS_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalSchema: "CQRS",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLEPERMISSIONS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ROLEPERMISSIONS_ROLES_ROLEID",
                        column: x => x.ROLEID,
                        principalSchema: "CQRS",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMINUSERGROUPS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINUSERGROUPS_USERGROUPS_USERGROUPID",
                        column: x => x.USERGROUPID,
                        principalSchema: "CQRS",
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPRESTRICTIONS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USERGROUPROLES",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USERGROUPROLES_USERGROUPS_USERGROUPID",
                        column: x => x.USERGROUPID,
                        principalSchema: "CQRS",
                        principalTable: "USERGROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OTPCODES",
                schema: "CQRS",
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
                    ROWVERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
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
                        principalSchema: "CQRS",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OTPCODES_USERS_USERID",
                        column: x => x.USERID,
                        principalSchema: "CQRS",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "REFRESHTOKENS",
                schema: "CQRS",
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
                        principalSchema: "CQRS",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_REFRESHTOKENS_USERS_USERID",
                        column: x => x.USERID,
                        principalSchema: "CQRS",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ADMINID",
                schema: "CQRS",
                table: "ADMINROLES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ADMINID_ROLEID_TENANTID",
                schema: "CQRS",
                table: "ADMINROLES",
                columns: new[] { "ADMINID", "ROLEID", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_EXPIRESAT",
                schema: "CQRS",
                table: "ADMINROLES",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ISDELETED",
                schema: "CQRS",
                table: "ADMINROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_ROLEID",
                schema: "CQRS",
                table: "ADMINROLES",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINROLES_TENANTID",
                schema: "CQRS",
                table: "ADMINROLES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ISACTIVE",
                schema: "CQRS",
                table: "ADMINS",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ISDELETED",
                schema: "CQRS",
                table: "ADMINS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID",
                schema: "CQRS",
                table: "ADMINS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID_ISACTIVE_ISDELETED",
                schema: "CQRS",
                table: "ADMINS",
                columns: new[] { "TENANTID", "ISACTIVE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_USERNAME",
                schema: "CQRS",
                table: "ADMINS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID",
                schema: "CQRS",
                table: "ADMINUSERGROUPS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ADMINID_USERGROUPID",
                schema: "CQRS",
                table: "ADMINUSERGROUPS",
                columns: new[] { "ADMINID", "USERGROUPID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_ISDELETED",
                schema: "CQRS",
                table: "ADMINUSERGROUPS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINUSERGROUPS_USERGROUPID",
                schema: "CQRS",
                table: "ADMINUSERGROUPS",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_CORRELATIONID",
                schema: "CQRS",
                table: "AUDITLOGS",
                column: "CORRELATIONID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_ENDPOINT_TIMESTAMP",
                schema: "CQRS",
                table: "AUDITLOGS",
                columns: new[] { "ENDPOINT", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_EVENTTYPE",
                schema: "CQRS",
                table: "AUDITLOGS",
                column: "EVENTTYPE");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_EVENTTYPE_TIMESTAMP",
                schema: "CQRS",
                table: "AUDITLOGS",
                columns: new[] { "EVENTTYPE", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TENANTID",
                schema: "CQRS",
                table: "AUDITLOGS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TENANTID_TIMESTAMP",
                schema: "CQRS",
                table: "AUDITLOGS",
                columns: new[] { "TENANTID", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_TIMESTAMP",
                schema: "CQRS",
                table: "AUDITLOGS",
                column: "TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_AUDITLOGS_USERID",
                schema: "CQRS",
                table: "AUDITLOGS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_ISDELETED",
                schema: "CQRS",
                table: "MENUITEMS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_PARENTMENUITEMID",
                schema: "CQRS",
                table: "MENUITEMS",
                column: "PARENTMENUITEMID");

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_SLUG",
                schema: "CQRS",
                table: "MENUITEMS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGETEMPLATES_KEY_LANGUAGE_TENANTID",
                schema: "CQRS",
                table: "MESSAGETEMPLATES",
                columns: new[] { "KEY", "LANGUAGE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATIONPREFERENCES_USERID_CHANNEL_CATEGORY",
                schema: "CQRS",
                table: "NOTIFICATIONPREFERENCES",
                columns: new[] { "USERID", "CHANNEL", "CATEGORY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_ADMINID",
                schema: "CQRS",
                table: "OTPCODES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_EMAIL_PURPOSE_EXPIRESAT",
                schema: "CQRS",
                table: "OTPCODES",
                columns: new[] { "EMAIL", "PURPOSE", "EXPIRESAT" });

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_EXPIRESAT",
                schema: "CQRS",
                table: "OTPCODES",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_OTPCODES_USERID",
                schema: "CQRS",
                table: "OTPCODES",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_CATEGORY",
                schema: "CQRS",
                table: "PERMISSIONS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_RESOURCE_ACTION",
                schema: "CQRS",
                table: "PERMISSIONS",
                columns: new[] { "RESOURCE", "ACTION" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_ADMINID",
                schema: "CQRS",
                table: "REFRESHTOKENS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_EXPIRESAT",
                schema: "CQRS",
                table: "REFRESHTOKENS",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_TOKEN",
                schema: "CQRS",
                table: "REFRESHTOKENS",
                column: "TOKEN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_REFRESHTOKENS_USERID",
                schema: "CQRS",
                table: "REFRESHTOKENS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_MENUITEMID",
                schema: "CQRS",
                table: "ROLEMENUITEMS",
                column: "MENUITEMID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_ROLEID",
                schema: "CQRS",
                table: "ROLEMENUITEMS",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEMENUITEMS_ROLEID_MENUITEMID",
                schema: "CQRS",
                table: "ROLEMENUITEMS",
                columns: new[] { "ROLEID", "MENUITEMID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_ISDELETED",
                schema: "CQRS",
                table: "ROLEPERMISSIONS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_PERMISSIONID",
                schema: "CQRS",
                table: "ROLEPERMISSIONS",
                column: "PERMISSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLEPERMISSIONS_ROLEID_PERMISSIONID",
                schema: "CQRS",
                table: "ROLEPERMISSIONS",
                columns: new[] { "ROLEID", "PERMISSIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CODE_TENANTID",
                schema: "CQRS",
                table: "ROLES",
                columns: new[] { "CODE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_ISDELETED",
                schema: "CQRS",
                table: "ROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANTID",
                schema: "CQRS",
                table: "ROLES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_TENANTID_ISDELETED",
                schema: "CQRS",
                table: "ROLES",
                columns: new[] { "TENANTID", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_CREATEDAT",
                schema: "CQRS",
                table: "SENTEMAILLOGS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_SENTBYADMINID",
                schema: "CQRS",
                table: "SENTEMAILLOGS",
                column: "SENTBYADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_ADMINID",
                schema: "CQRS",
                table: "TENANTMENUOVERRIDES",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_MENUITEMID_TENANTID_ADMINID",
                schema: "CQRS",
                table: "TENANTMENUOVERRIDES",
                columns: new[] { "MENUITEMID", "TENANTID", "ADMINID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL AND \"ADMINID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_SCOPE",
                schema: "CQRS",
                table: "TENANTMENUOVERRIDES",
                column: "SCOPE");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMENUOVERRIDES_TENANTID",
                schema: "CQRS",
                table: "TENANTMENUOVERRIDES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_PERMISSIONID",
                schema: "CQRS",
                table: "TENANTPERMISSIONS",
                column: "PERMISSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID",
                schema: "CQRS",
                table: "TENANTPERMISSIONS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTPERMISSIONS_TENANTID_PERMISSIONID",
                schema: "CQRS",
                table: "TENANTPERMISSIONS",
                columns: new[] { "TENANTID", "PERMISSIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_CODE",
                schema: "CQRS",
                table: "TENANTS",
                column: "CODE",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_HIERARCHYPATH",
                schema: "CQRS",
                table: "TENANTS",
                column: "HIERARCHYPATH");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED",
                schema: "CQRS",
                table: "TENANTS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED_HIERARCHYPATH",
                schema: "CQRS",
                table: "TENANTS",
                columns: new[] { "ISDELETED", "HIERARCHYPATH" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_ISDELETED_PARENTTENANTID",
                schema: "CQRS",
                table: "TENANTS",
                columns: new[] { "ISDELETED", "PARENTTENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_PARENTTENANTID",
                schema: "CQRS",
                table: "TENANTS",
                column: "PARENTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTSETTINGS_TENANTID",
                schema: "CQRS",
                table: "TENANTSETTINGS",
                column: "TENANTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPRESTRICTIONS_ISDELETED",
                schema: "CQRS",
                table: "USERGROUPRESTRICTIONS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPRESTRICTIONS_USERGROUPID",
                schema: "CQRS",
                table: "USERGROUPRESTRICTIONS",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_ISDELETED",
                schema: "CQRS",
                table: "USERGROUPROLES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_ROLEID",
                schema: "CQRS",
                table: "USERGROUPROLES",
                column: "ROLEID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_USERGROUPID",
                schema: "CQRS",
                table: "USERGROUPROLES",
                column: "USERGROUPID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPROLES_USERGROUPID_ROLEID",
                schema: "CQRS",
                table: "USERGROUPROLES",
                columns: new[] { "USERGROUPID", "ROLEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_ISACTIVE",
                schema: "CQRS",
                table: "USERGROUPS",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_ISDELETED",
                schema: "CQRS",
                table: "USERGROUPS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_TENANTID",
                schema: "CQRS",
                table: "USERGROUPS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_USERGROUPS_TENANTID_CODE",
                schema: "CQRS",
                table: "USERGROUPS",
                columns: new[] { "TENANTID", "CODE" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERNOTIFICATIONS_CREATEDAT",
                schema: "CQRS",
                table: "USERNOTIFICATIONS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_USERNOTIFICATIONS_USERID_ISREAD_CREATEDAT",
                schema: "CQRS",
                table: "USERNOTIFICATIONS",
                columns: new[] { "USERID", "ISREAD", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_EMAIL",
                schema: "CQRS",
                table: "USERS",
                column: "EMAIL",
                unique: true,
                filter: "\"EMAIL\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_ISDELETED",
                schema: "CQRS",
                table: "USERS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_PHONENUMBER",
                schema: "CQRS",
                table: "USERS",
                column: "PHONENUMBER");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANTID",
                schema: "CQRS",
                table: "USERS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_TENANTID_ISACTIVE_ISDELETED",
                schema: "CQRS",
                table: "USERS",
                columns: new[] { "TENANTID", "ISACTIVE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USERNAME",
                schema: "CQRS",
                table: "USERS",
                column: "USERNAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_ISSUCCESS",
                schema: "CQRS",
                table: "WebhookDeliveryLogs",
                column: "ISSUCCESS");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT",
                schema: "CQRS",
                table: "WebhookDeliveryLogs",
                columns: new[] { "SUBSCRIPTIONID", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE",
                schema: "CQRS",
                table: "WebhookSubscriptions",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_ISDELETED",
                schema: "CQRS",
                table: "WebhookSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_TENANTID",
                schema: "CQRS",
                table: "WebhookSubscriptions",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMINROLES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "ADMINUSERGROUPS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "AUDITLOGS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "MESSAGETEMPLATES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "NOTIFICATIONPREFERENCES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "OTPCODES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "REFRESHTOKENS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "ROLEMENUITEMS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "ROLEPERMISSIONS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "SENTEMAILLOGS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "TENANTMENUOVERRIDES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "TENANTPERMISSIONS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "TENANTSETTINGS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "USERGROUPRESTRICTIONS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "USERGROUPROLES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "USERNOTIFICATIONS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "WebhookDeliveryLogs",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "ADMINS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "USERS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "MENUITEMS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "PERMISSIONS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "ROLES",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "USERGROUPS",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "WebhookSubscriptions",
                schema: "CQRS");

            migrationBuilder.DropTable(
                name: "TENANTS",
                schema: "CQRS");
        }
    }
}
