using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RemoveBundleEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BundleFeatureRules");

            migrationBuilder.DropTable(
                name: "BundlePermissionRules");

            migrationBuilder.DropTable(
                name: "EditionBundles");

            migrationBuilder.DropTable(
                name: "Bundles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bundles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDBYTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISRETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCOPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bundles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "BundleFeatureRules",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BUNDLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FEATURENAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundleFeatureRules", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BundleFeatureRules_Bundles_BUNDLEID",
                        column: x => x.BUNDLEID,
                        principalTable: "Bundles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BundlePermissionRules",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BUNDLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PERMISSIONCODE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundlePermissionRules", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BundlePermissionRules_Bundles_BUNDLEID",
                        column: x => x.BUNDLEID,
                        principalTable: "Bundles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EditionBundles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BUNDLEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionBundles", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Bundles_BUNDLEID",
                        column: x => x.BUNDLEID,
                        principalTable: "Bundles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_BUNDLEID",
                table: "BundleFeatureRules",
                column: "BUNDLEID");

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_BUNDLEID_FEATURENAME",
                table: "BundleFeatureRules",
                columns: new[] { "BUNDLEID", "FEATURENAME" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_ISDELETED",
                table: "BundleFeatureRules",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_BUNDLEID",
                table: "BundlePermissionRules",
                column: "BUNDLEID");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_BUNDLEID_PERMISSIONCODE",
                table: "BundlePermissionRules",
                columns: new[] { "BUNDLEID", "PERMISSIONCODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_ISDELETED",
                table: "BundlePermissionRules",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_CREATEDBYTENANTID",
                table: "Bundles",
                column: "CREATEDBYTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_ISDELETED",
                table: "Bundles",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_ISRETIRED",
                table: "Bundles",
                column: "ISRETIRED");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_NAME",
                table: "Bundles",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_SCOPE",
                table: "Bundles",
                column: "SCOPE");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_BUNDLEID",
                table: "EditionBundles",
                column: "BUNDLEID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_EDITIONID",
                table: "EditionBundles",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_EDITIONID_BUNDLEID",
                table: "EditionBundles",
                columns: new[] { "EDITIONID", "BUNDLEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_ISDELETED",
                table: "EditionBundles",
                column: "ISDELETED");
        }
    }
}
