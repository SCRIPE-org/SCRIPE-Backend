using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWorkspacesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ISSYSTEM",
                table: "MENUITEMS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WORKSPACEID",
                table: "MENUITEMS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WORKSPACES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ICON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    ISENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    COLORHUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLORCHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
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
                    table.PrimaryKey("PK_WORKSPACES", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MENUITEMS_WORKSPACEID",
                table: "MENUITEMS",
                column: "WORKSPACEID");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_ISDELETED",
                table: "WORKSPACES",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_ISENABLED",
                table: "WORKSPACES",
                column: "ISENABLED");

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_KEY",
                table: "WORKSPACES",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WORKSPACES_SORTORDER",
                table: "WORKSPACES",
                column: "SORTORDER");

            migrationBuilder.AddForeignKey(
                name: "FK_MENUITEMS_WORKSPACES_WORKSPACEID",
                table: "MENUITEMS",
                column: "WORKSPACEID",
                principalTable: "WORKSPACES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MENUITEMS_WORKSPACES_WORKSPACEID",
                table: "MENUITEMS");

            migrationBuilder.DropTable(
                name: "WORKSPACES");

            migrationBuilder.DropIndex(
                name: "IX_MENUITEMS_WORKSPACEID",
                table: "MENUITEMS");

            migrationBuilder.DropColumn(
                name: "ISSYSTEM",
                table: "MENUITEMS");

            migrationBuilder.DropColumn(
                name: "WORKSPACEID",
                table: "MENUITEMS");
        }
    }
}
