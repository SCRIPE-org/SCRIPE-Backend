using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldValues type.
    /// </summary>
    public partial class AddCustomFieldValues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_VALUES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOM_FIELD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    OWNER_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE_TEXT = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    VALUE_NUMBER = table.Column<decimal>(type: "DECIMAL(18,6)", precision: 18, scale: 6, nullable: true),
                    VALUE_BOOLEAN = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    VALUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_VALUES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOM_FIELD_VALUES_CUSTOM_FIELDS_CUSTOM_FIELD_ID",
                        column: x => x.CUSTOM_FIELD_ID,
                        principalTable: "CUSTOM_FIELDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_CUSTOM_FIELD_ID",
                table: "CUSTOM_FIELD_VALUES",
                column: "CUSTOM_FIELD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_TENANT_ID",
                table: "CUSTOM_FIELD_VALUES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_TENANT_ID_ENTITY_TYPE_KEY_OWNER_ENTITY_ID_CUSTOM_FIELD_ID",
                table: "CUSTOM_FIELD_VALUES",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "OWNER_ENTITY_ID", "CUSTOM_FIELD_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_VALUES");
        }
    }
}
