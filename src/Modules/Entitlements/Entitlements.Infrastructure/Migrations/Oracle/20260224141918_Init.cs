using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Editions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISRETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATEDBYTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_Editions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Features",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    VALUETYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_Features", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STARTDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIALENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRACEPERIODENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EditionFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionFeatures", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Features_FEATUREID",
                        column: x => x.FEATUREID,
                        principalTable: "Features",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureOverrides",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TenantFeatureOverrides", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantFeatureOverrides_Features_FEATUREID",
                        column: x => x.FEATUREID,
                        principalTable: "Features",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EDITIONID",
                table: "EditionFeatures",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EDITIONID_FEATUREID",
                table: "EditionFeatures",
                columns: new[] { "EDITIONID", "FEATUREID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_FEATUREID",
                table: "EditionFeatures",
                column: "FEATUREID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_ISDELETED",
                table: "EditionFeatures",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_CREATEDBYTENANTID",
                table: "Editions",
                column: "CREATEDBYTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_ISDELETED",
                table: "Editions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_ISRETIRED",
                table: "Editions",
                column: "ISRETIRED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_NAME",
                table: "Editions",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Features_ISDELETED",
                table: "Features",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Features_MODULE",
                table: "Features",
                column: "MODULE");

            migrationBuilder.CreateIndex(
                name: "IX_Features_NAME",
                table: "Features",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_FEATUREID",
                table: "TenantFeatureOverrides",
                column: "FEATUREID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_ISDELETED",
                table: "TenantFeatureOverrides",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID",
                table: "TenantFeatureOverrides",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides",
                columns: new[] { "TENANTID", "FEATUREID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_EDITIONID",
                table: "TenantSubscriptions",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_GRACEPERIODENDSAT",
                table: "TenantSubscriptions",
                column: "GRACEPERIODENDSAT");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_ISDELETED",
                table: "TenantSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TENANTID",
                table: "TenantSubscriptions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TENANTID_TYPE_STATUS",
                table: "TenantSubscriptions",
                columns: new[] { "TENANTID", "TYPE", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TRIALENDSAT",
                table: "TenantSubscriptions",
                column: "TRIALENDSAT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionFeatures");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "Features");

            migrationBuilder.DropTable(
                name: "Editions");
        }
    }
}
