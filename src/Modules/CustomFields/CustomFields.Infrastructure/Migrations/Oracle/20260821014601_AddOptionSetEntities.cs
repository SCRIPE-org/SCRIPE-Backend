using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOptionSetEntities type.
    /// </summary>
    public partial class AddOptionSetEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OPTION_SETS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STABLE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LABEL_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABEL_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_SYSTEM_MANAGED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OPTION_SETS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OPTION_SET_VERSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPTION_SET_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OPTION_SET_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPTION_SET_VERSIONS_OPTION_SETS_OPTION_SET_ID",
                        column: x => x.OPTION_SET_ID,
                        principalTable: "OPTION_SETS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OPTION_SET_ITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPTION_SET_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LABEL_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABEL_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    COLOR = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    ICON_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OPTION_SET_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OPTION_SET_ITEMS_OPTION_SET_VERSIONS_OPTION_SET_VERSION_ID",
                        column: x => x.OPTION_SET_VERSION_ID,
                        principalTable: "OPTION_SET_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS",
                column: "OPTION_SET_VERSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_FIELD_VERSION_ID_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS",
                columns: new[] { "FIELD_VERSION_ID", "OPTION_SET_ITEM_ID" },
                unique: true,
                filter: "\"OPTION_SET_ITEM_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS",
                column: "OPTION_SET_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_ITEMS_OPTION_SET_VERSION_ID_KEY",
                table: "OPTION_SET_ITEMS",
                columns: new[] { "OPTION_SET_VERSION_ID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_ITEMS_TENANT_ID",
                table: "OPTION_SET_ITEMS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_OPTION_SET_ID_STATUS",
                table: "OPTION_SET_VERSIONS",
                columns: new[] { "OPTION_SET_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_OPTION_SET_ID_VERSION_NUMBER",
                table: "OPTION_SET_VERSIONS",
                columns: new[] { "OPTION_SET_ID", "VERSION_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SET_VERSIONS_TENANT_ID",
                table: "OPTION_SET_VERSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SETS_TENANT_ID",
                table: "OPTION_SETS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OPTION_SETS_TENANT_ID_STABLE_KEY",
                table: "OPTION_SETS",
                columns: new[] { "TENANT_ID", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_FIELD_OPTIONS_OPTION_SET_ITEMS_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS",
                column: "OPTION_SET_ITEM_ID",
                principalTable: "OPTION_SET_ITEMS",
                principalColumn: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_FIELD_VERSIONS_OPTION_SET_VERSIONS_OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS",
                column: "OPTION_SET_VERSION_ID",
                principalTable: "OPTION_SET_VERSIONS",
                principalColumn: "ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FIELD_OPTIONS_OPTION_SET_ITEMS_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_FIELD_VERSIONS_OPTION_SET_VERSIONS_OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS");

            migrationBuilder.DropTable(
                name: "OPTION_SET_ITEMS");

            migrationBuilder.DropTable(
                name: "OPTION_SET_VERSIONS");

            migrationBuilder.DropTable(
                name: "OPTION_SETS");

            migrationBuilder.DropIndex(
                name: "IX_FIELD_VERSIONS_OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS");

            migrationBuilder.DropIndex(
                name: "IX_FIELD_OPTIONS_FIELD_VERSION_ID_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS");

            migrationBuilder.DropIndex(
                name: "IX_FIELD_OPTIONS_OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS");

            migrationBuilder.DropColumn(
                name: "OPTION_SET_VERSION_ID",
                table: "FIELD_VERSIONS");

            migrationBuilder.DropColumn(
                name: "OPTION_SET_ITEM_ID",
                table: "FIELD_OPTIONS");
        }
    }
}
