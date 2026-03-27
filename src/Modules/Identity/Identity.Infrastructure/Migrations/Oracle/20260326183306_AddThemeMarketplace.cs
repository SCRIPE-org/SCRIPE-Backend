using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddThemeMarketplace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ACCENTCOLOR",
                table: "LOGINTHEMES",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AUTHORNAME",
                table: "LOGINTHEMES",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "COMPATIBLELAYOUTS",
                table: "LOGINTHEMES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DEPRECATEDAT",
                table: "LOGINTHEMES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DEPRECATIONNOTICE",
                table: "LOGINTHEMES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FEATUREDUNTIL",
                table: "LOGINTHEMES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HASACCESSIBILITYPRESET",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HASCONTENTBLOCKS",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HASDARKMODE",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISFEATURED",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISNEW",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LIKECOUNT",
                table: "LOGINTHEMES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LONGDESCRIPTION",
                table: "LOGINTHEMES",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PREVIEWDARKIMAGEURL",
                table: "LOGINTHEMES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PUBLISHEDAT",
                table: "LOGINTHEMES",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REPLACEDBYSLUG",
                table: "LOGINTHEMES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SCREENSHOTSJSON",
                table: "LOGINTHEMES",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TAGSJSON",
                table: "LOGINTHEMES",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TARGETINDUSTRY",
                table: "LOGINTHEMES",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VERSION",
                table: "LOGINTHEMES",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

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
                name: "IX_LOGINTHEMES_TARGETINDUSTRY",
                table: "LOGINTHEMES",
                column: "TARGETINDUSTRY");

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TENANTTHEMEFAVORITES");

            migrationBuilder.DropTable(
                name: "THEMEAPPLYLOGS");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_LIKECOUNT",
                table: "LOGINTHEMES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_ISACTIVE_USAGECOUNT",
                table: "LOGINTHEMES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_ISFEATURED",
                table: "LOGINTHEMES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_ISNEW",
                table: "LOGINTHEMES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_TARGETINDUSTRY",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "ACCENTCOLOR",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "AUTHORNAME",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "COMPATIBLELAYOUTS",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "DEPRECATEDAT",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "DEPRECATIONNOTICE",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "FEATUREDUNTIL",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "HASACCESSIBILITYPRESET",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "HASCONTENTBLOCKS",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "HASDARKMODE",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "ISFEATURED",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "ISNEW",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "LIKECOUNT",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "LONGDESCRIPTION",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "PREVIEWDARKIMAGEURL",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "PUBLISHEDAT",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "REPLACEDBYSLUG",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "SCREENSHOTSJSON",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "TAGSJSON",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "TARGETINDUSTRY",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "VERSION",
                table: "LOGINTHEMES");
        }
    }
}
