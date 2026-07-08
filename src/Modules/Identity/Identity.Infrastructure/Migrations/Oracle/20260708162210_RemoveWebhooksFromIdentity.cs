using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RemoveWebhooksFromIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WEBHOOKDELIVERYLOGS");

            migrationBuilder.DropTable(
                name: "WEBHOOKSUBSCRIPTIONS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WEBHOOKSUBSCRIPTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONSECUTIVEFAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EVENTS = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: false),
                    FAILEDDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LASTDELIVERYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTDELIVERYSTATUS = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    MAXCONSECUTIVEFAILURES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXRETRIES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIOUSSECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    PREVIOUSSECRETEXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SECRET = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    SUCCESSFULDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TOTALDELIVERIES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WEBHOOKSUBSCRIPTIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WEBHOOKDELIVERYLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATTEMPTNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    EVENTDELIVERYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENTTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    HTTPSTATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LATENCYMS = table.Column<double>(type: "BINARY_DOUBLE", nullable: false),
                    MAXATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEXTRETRYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PAYLOADJSON = table.Column<string>(type: "CLOB", nullable: false),
                    REQUESTHEADERS = table.Column<string>(type: "CLOB", nullable: true),
                    REQUESTURL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    RESPONSEBODY = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WEBHOOKDELIVERYLOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WEBHOOKDELIVERYLOGS_WEBHOOKSUBSCRIPTIONS_SUBSCRIPTIONID",
                        column: x => x.SUBSCRIPTIONID,
                        principalTable: "WEBHOOKSUBSCRIPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_CREATEDAT",
                table: "WEBHOOKDELIVERYLOGS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_EVENTDELIVERYID",
                table: "WEBHOOKDELIVERYLOGS",
                column: "EVENTDELIVERYID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_EVENTTENANTID",
                table: "WEBHOOKDELIVERYLOGS",
                column: "EVENTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_STATUS_NEXTRETRYAT",
                table: "WEBHOOKDELIVERYLOGS",
                columns: new[] { "STATUS", "NEXTRETRYAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID",
                table: "WEBHOOKDELIVERYLOGS",
                column: "SUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKDELIVERYLOGS_SUBSCRIPTIONID_CREATEDAT",
                table: "WEBHOOKDELIVERYLOGS",
                columns: new[] { "SUBSCRIPTIONID", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE",
                table: "WEBHOOKSUBSCRIPTIONS",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_ISACTIVE_TENANTID",
                table: "WEBHOOKSUBSCRIPTIONS",
                columns: new[] { "ISACTIVE", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOKSUBSCRIPTIONS_TENANTID",
                table: "WEBHOOKSUBSCRIPTIONS",
                column: "TENANTID");
        }
    }
}
