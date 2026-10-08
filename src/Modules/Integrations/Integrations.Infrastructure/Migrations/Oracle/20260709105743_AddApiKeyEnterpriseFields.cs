using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddApiKeyEnterpriseFields type.
    /// </summary>
    public partial class AddApiKeyEnterpriseFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ALERTTHRESHOLDPERCENT",
                table: "ApiKeys",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BURSTALLOWANCEPERCENT",
                table: "ApiKeys",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DESCRIPTION",
                table: "ApiKeys",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IPWHITELIST",
                table: "ApiKeys",
                type: "CLOB",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LASTUSEDAT",
                table: "ApiKeys",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LASTUSEDFROMIP",
                table: "ApiKeys",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MONTHLYQUOTA",
                table: "ApiKeys",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QUOTARESETDAY",
                table: "ApiKeys",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RATELIMITPERMINUTE",
                table: "ApiKeys",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TOTALFAILUREHITS",
                table: "ApiKeys",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TOTALHITS",
                table: "ApiKeys",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TOTALSUCCESSHITS",
                table: "ApiKeys",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "ApiKeyDailyStats",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APIKEYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    TOTALHITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    SUCCESSHITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    FAILUREHITS = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    AVGRESPONSETIMEMS = table.Column<double>(type: "BINARY_DOUBLE", precision: 10, scale: 2, nullable: false),
                    PEAKHITSINHOUR = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyDailyStats", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ApiKeyDailyStats_ApiKeys_APIKEYID",
                        column: x => x.APIKEYID,
                        principalTable: "ApiKeys",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyScopeChangeLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APIKEYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUSSCOPES = table.Column<string>(type: "CLOB", nullable: false),
                    NEWSCOPES = table.Column<string>(type: "CLOB", nullable: false),
                    CHANGEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CHANGEDBYUSERID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CHANGEDBYUSERNAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyScopeChangeLogs", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ApiKeyScopeChangeLogs_ApiKeys_APIKEYID",
                        column: x => x.APIKEYID,
                        principalTable: "ApiKeys",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyUsageLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APIKEYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENDPOINT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    METHOD = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUSCODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSETIMEMS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IPADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    REQUESTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyUsageLogs", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ApiKeyUsageLogs_ApiKeys_APIKEYID",
                        column: x => x.APIKEYID,
                        principalTable: "ApiKeys",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_APIKEYID_DATE",
                table: "ApiKeyDailyStats",
                columns: new[] { "APIKEYID", "DATE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_DATE",
                table: "ApiKeyDailyStats",
                column: "DATE");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyScopeChangeLogs_APIKEYID_CHANGEDAT",
                table: "ApiKeyScopeChangeLogs",
                columns: new[] { "APIKEYID", "CHANGEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_APIKEYID_REQUESTEDAT",
                table: "ApiKeyUsageLogs",
                columns: new[] { "APIKEYID", "REQUESTEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_REQUESTEDAT",
                table: "ApiKeyUsageLogs",
                column: "REQUESTEDAT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiKeyDailyStats");

            migrationBuilder.DropTable(
                name: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropTable(
                name: "ApiKeyUsageLogs");

            migrationBuilder.DropColumn(
                name: "ALERTTHRESHOLDPERCENT",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "BURSTALLOWANCEPERCENT",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "DESCRIPTION",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "IPWHITELIST",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "LASTUSEDAT",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "LASTUSEDFROMIP",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "MONTHLYQUOTA",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "QUOTARESETDAY",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "RATELIMITPERMINUTE",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TOTALFAILUREHITS",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TOTALHITS",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TOTALSUCCESSHITS",
                table: "ApiKeys");
        }
    }
}
