using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the InitialCommunication type.
    /// </summary>
    public partial class InitialCommunication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChannelConfigurations",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANNEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROVIDER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    CONFIGURATIONJSON = table.Column<string>(type: "CLOB", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LASTTESTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TESTSTATUS = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_ChannelConfigurations", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "MessageTemplates",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CHANNEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_MessageTemplates", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SENTEMAILLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TO = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    BODY = table.Column<string>(type: "CLOB", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SCHEDULEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    SENTBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEMPLATEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    RECIPIENTTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECIPIENTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    BCC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ORIGINALEMAILID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTACHMENTS = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SENDERROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                name: "SentSmsLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PHONENUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    MESSAGE = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    DELIVERYSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DELIVEREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILUREREASON = table.Column<string>(type: "CLOB", nullable: true),
                    CORRELATIONID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_SentSmsLogs", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "MessageTemplateVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEMPLATEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    BODYHTML = table.Column<string>(type: "CLOB", nullable: true),
                    BODYTEXT = table.Column<string>(type: "CLOB", nullable: true),
                    VARIABLES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PUBLISHEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISIMMUTABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_MessageTemplateVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MessageTemplateVersions_MessageTemplates_TEMPLATEID",
                        column: x => x.TEMPLATEID,
                        principalTable: "MessageTemplates",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryAttempts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SENTEMAILLOGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATTEMPTNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ATTEMPTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RESULTCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    RESULTMESSAGE = table.Column<string>(type: "CLOB", nullable: true),
                    ISSUCCESSFUL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_DeliveryAttempts", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DeliveryAttempts_SENTEMAILLOGS_SENTEMAILLOGID",
                        column: x => x.SENTEMAILLOGID,
                        principalTable: "SENTEMAILLOGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChannelConfigurations_TENANTID_CHANNEL",
                table: "ChannelConfigurations",
                columns: new[] { "TENANTID", "CHANNEL" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryAttempts_SENTEMAILLOGID",
                table: "DeliveryAttempts",
                column: "SENTEMAILLOGID");

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplates_KEY_LANGUAGE_TENANTID",
                table: "MessageTemplates",
                columns: new[] { "KEY", "LANGUAGE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MessageTemplateVersions_TEMPLATEID",
                table: "MessageTemplateVersions",
                column: "TEMPLATEID");

            migrationBuilder.CreateIndex(
                name: "IX_SentSmsLogs_SENTAT",
                table: "SentSmsLogs",
                column: "SENTAT");

            migrationBuilder.CreateIndex(
                name: "IX_SentSmsLogs_TENANTID",
                table: "SentSmsLogs",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChannelConfigurations");

            migrationBuilder.DropTable(
                name: "DeliveryAttempts");

            migrationBuilder.DropTable(
                name: "MessageTemplateVersions");

            migrationBuilder.DropTable(
                name: "SentSmsLogs");

            migrationBuilder.DropTable(
                name: "SENTEMAILLOGS");

            migrationBuilder.DropTable(
                name: "MessageTemplates");
        }
    }
}
