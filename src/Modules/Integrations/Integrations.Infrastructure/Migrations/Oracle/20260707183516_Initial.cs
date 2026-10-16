using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Initial type.
    /// </summary>
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApiKeys",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PREFIX = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    KEYHASH = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SCOPES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_ApiKeys", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Integrations",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_Integrations", x => x.ID);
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

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_KEYHASH",
                table: "ApiKeys",
                column: "KEYHASH",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_TENANTID",
                table: "ApiKeys",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_TENANTID_PREFIX",
                table: "ApiKeys",
                columns: new[] { "TENANTID", "PREFIX" });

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
                name: "IX_WebhookSubscriptions_TENANTID",
                table: "WebhookSubscriptions",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiKeys");

            migrationBuilder.DropTable(
                name: "Integrations");

            migrationBuilder.DropTable(
                name: "WebhookDeliveryLogs");

            migrationBuilder.DropTable(
                name: "WebhookSubscriptions");
        }
    }
}
