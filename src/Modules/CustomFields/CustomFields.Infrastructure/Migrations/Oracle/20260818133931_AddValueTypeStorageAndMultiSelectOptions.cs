using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddValueTypeStorageAndMultiSelectOptions type.
    /// </summary>
    public partial class AddValueTypeStorageAndMultiSelectOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "VALUE_DATE_ONLY",
                table: "ENTITY_FIELD_VALUES",
                type: "DATE",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_LONG_TEXT",
                table: "ENTITY_FIELD_VALUES",
                type: "CLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_TIME_ZONE_ID",
                table: "ENTITY_FIELD_VALUES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VALUE_DATE_ONLY",
                table: "CUSTOM_FIELD_VALUES",
                type: "DATE",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_LONG_TEXT",
                table: "CUSTOM_FIELD_VALUES",
                type: "CLOB",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_TIME_ZONE_ID",
                table: "CUSTOM_FIELD_VALUES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ENTITY_FIELD_VALUE_OPTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_FIELD_VALUE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_OPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    OPTION_LABEL_SNAPSHOT = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_ENTITY_FIELD_VALUE_OPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.ENTITY_FIELD_VALUE_ID,
                        principalTable: "ENTITY_FIELD_VALUES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.FIELD_OPTION_ID,
                        principalTable: "FIELD_OPTIONS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                columns: new[] { "ENTITY_FIELD_VALUE_ID", "FIELD_OPTION_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                column: "FIELD_OPTION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                table: "ENTITY_FIELD_VALUE_OPTIONS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ENTITY_FIELD_VALUE_OPTIONS");

            migrationBuilder.DropColumn(
                name: "VALUE_DATE_ONLY",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_LONG_TEXT",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TIME_ZONE_ID",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_DATE_ONLY",
                table: "CUSTOM_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_LONG_TEXT",
                table: "CUSTOM_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TIME_ZONE_ID",
                table: "CUSTOM_FIELD_VALUES");
        }
    }
}
