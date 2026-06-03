using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AuthSystemSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "IX_WEBAUTHNCHALLENGES_ADMINID_CEREMONYTYPE",
                table: "WEBAUTHNCHALLENGES",
                columns: new[] { "ADMINID", "CEREMONYTYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_WEBAUTHNCHALLENGES_EXPIRESAT",
                table: "WEBAUTHNCHALLENGES",
                column: "EXPIRESAT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMINPASSKEYS");

            migrationBuilder.DropTable(
                name: "QRLOGINSESSIONS");

            migrationBuilder.DropTable(
                name: "WEBAUTHNCHALLENGES");
        }
    }
}
