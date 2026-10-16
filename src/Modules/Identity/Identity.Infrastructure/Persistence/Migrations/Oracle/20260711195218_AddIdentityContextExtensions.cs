using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddIdentityContextExtensions type.
    /// </summary>
    public partial class AddIdentityContextExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DEVICEREGISTRATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEVICEIDENTIFIER = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DEVICENAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PLATFORM = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    PUSHTOKEN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    REGISTEREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LASTSEENAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISREVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_DEVICEREGISTRATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DEVICEREGISTRATIONS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DEVICEREGISTRATIONS_USERS_USERID",
                        column: x => x.USERID,
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SCOPEGRANTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    GRANTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ISREVOKED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVOKEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_SCOPEGRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SCOPEGRANTS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SCOPEGRANTS_PERMISSIONS_PERMISSIONID",
                        column: x => x.PERMISSIONID,
                        principalTable: "PERMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANTMEMBERSHIPS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MEMBERTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EFFECTIVEROLECODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GRANTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRANTEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_TENANTMEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTMEMBERSHIPS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANTMEMBERSHIPS_TENANTS_MEMBERTENANTID",
                        column: x => x.MEMBERTENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DEVICEREGISTRATIONS_ADMINID",
                table: "DEVICEREGISTRATIONS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_DEVICEREGISTRATIONS_DEVICEIDENTIFIER",
                table: "DEVICEREGISTRATIONS",
                column: "DEVICEIDENTIFIER",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DEVICEREGISTRATIONS_ISDELETED",
                table: "DEVICEREGISTRATIONS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_DEVICEREGISTRATIONS_USERID",
                table: "DEVICEREGISTRATIONS",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPEGRANTS_ADMINID",
                table: "SCOPEGRANTS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPEGRANTS_ADMINID_PERMISSIONID_ISREVOKED",
                table: "SCOPEGRANTS",
                columns: new[] { "ADMINID", "PERMISSIONID", "ISREVOKED" });

            migrationBuilder.CreateIndex(
                name: "IX_SCOPEGRANTS_EXPIRESAT",
                table: "SCOPEGRANTS",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPEGRANTS_ISDELETED",
                table: "SCOPEGRANTS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SCOPEGRANTS_PERMISSIONID",
                table: "SCOPEGRANTS",
                column: "PERMISSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMEMBERSHIPS_ADMINID",
                table: "TENANTMEMBERSHIPS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMEMBERSHIPS_ADMINID_MEMBERTENANTID",
                table: "TENANTMEMBERSHIPS",
                columns: new[] { "ADMINID", "MEMBERTENANTID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMEMBERSHIPS_EXPIRESAT",
                table: "TENANTMEMBERSHIPS",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMEMBERSHIPS_ISDELETED",
                table: "TENANTMEMBERSHIPS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTMEMBERSHIPS_MEMBERTENANTID",
                table: "TENANTMEMBERSHIPS",
                column: "MEMBERTENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DEVICEREGISTRATIONS");

            migrationBuilder.DropTable(
                name: "SCOPEGRANTS");

            migrationBuilder.DropTable(
                name: "TENANTMEMBERSHIPS");
        }
    }
}
