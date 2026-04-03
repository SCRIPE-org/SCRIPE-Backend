using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class DashboardPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DASHBOARDPRESETS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    THEMEDATAJSON = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: true),
                    ACCENTCOLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    PREVIEWIMAGEURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISPLAYORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TAGSJSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_DASHBOARDPRESETS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DASHBOARDPRESETS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_CATEGORY",
                table: "DASHBOARDPRESETS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_ISDELETED",
                table: "DASHBOARDPRESETS",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_ISSYSTEM",
                table: "DASHBOARDPRESETS",
                column: "ISSYSTEM");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_SLUG",
                table: "DASHBOARDPRESETS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID",
                table: "DASHBOARDPRESETS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARDPRESETS_TENANTID_ISDELETED_ISACTIVE",
                table: "DASHBOARDPRESETS",
                columns: new[] { "TENANTID", "ISDELETED", "ISACTIVE" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DASHBOARDPRESETS");
        }
    }
}
