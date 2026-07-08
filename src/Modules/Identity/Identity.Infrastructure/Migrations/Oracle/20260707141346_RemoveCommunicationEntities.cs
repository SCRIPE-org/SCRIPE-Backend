using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RemoveCommunicationEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MESSAGETEMPLATES");

            migrationBuilder.DropTable(
                name: "SENTEMAILLOGS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MESSAGETEMPLATES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BODY = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: false),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    CHANNEL = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESIGNVARIABLES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LANGUAGE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    LASTUSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PLACEHOLDERSCHEMA = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TAGS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USAGECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MESSAGETEMPLATES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SENTEMAILLOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATTACHMENTS = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    BCC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    BODY = table.Column<string>(type: "CLOB", nullable: false),
                    CC = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ORIGINALEMAILID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECIPIENTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECIPIENTTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    RETRYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCHEDULEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENDERROLE = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false, defaultValue: "Default"),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SENTBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    TEMPLATEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TO = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SENTEMAILLOGS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGETEMPLATES_KEY_LANGUAGE_TENANTID",
                table: "MESSAGETEMPLATES",
                columns: new[] { "KEY", "LANGUAGE", "TENANTID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_CREATEDAT",
                table: "SENTEMAILLOGS",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_SENTEMAILLOGS_SENTBYADMINID",
                table: "SENTEMAILLOGS",
                column: "SENTBYADMINID");
        }
    }
}
