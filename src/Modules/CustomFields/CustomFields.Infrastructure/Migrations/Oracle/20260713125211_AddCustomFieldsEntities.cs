using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldsEntities type.
    /// </summary>
    public partial class AddCustomFieldsEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomFields",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITYTYPEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LABELEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABELAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VALUETYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISREQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    OPTIONS = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_CustomFields", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFields_TENANTID",
                table: "CustomFields",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFields_TENANTID_ENTITYTYPEKEY_KEY",
                table: "CustomFields",
                columns: new[] { "TENANTID", "ENTITYTYPEKEY", "KEY" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomFields");
        }
    }
}
