using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class EditionVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CURRENTVERSION",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "OVERFLOWPOLICY",
                table: "Editions",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Block");

            migrationBuilder.CreateTable(
                name: "EditionVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGENOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROLLOUTSTRATEGY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    SCHEDULEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANARYPERCENTAGE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    FEATUREVALUESJSON = table.Column<string>(type: "CLOB", nullable: false),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_EditionVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionVersions_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_EDITIONID_VERSIONNUMBER",
                table: "EditionVersions",
                columns: new[] { "EDITIONID", "VERSIONNUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_ISDELETED",
                table: "EditionVersions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_STATUS",
                table: "EditionVersions",
                column: "STATUS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropColumn(
                name: "CURRENTVERSION",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "OVERFLOWPOLICY",
                table: "Editions");
        }
    }
}
