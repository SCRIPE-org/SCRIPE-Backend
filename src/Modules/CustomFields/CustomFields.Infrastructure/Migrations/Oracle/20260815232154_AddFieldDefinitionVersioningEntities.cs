using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddFieldDefinitionVersioningEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EXTENSIBLE_ENTITY_TYPES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    OWNING_MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DISPLAY_NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAY_NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PERMISSION_RESOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    HAS_FRONTEND_SCREEN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_EXTENSIBLE_ENTITY_TYPES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "FIELD_GROUPS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LABEL_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABEL_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_GROUPS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "FIELD_DEFINITIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    STABLE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LABEL_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABEL_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IS_REQUIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SEARCHABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_EXPORTABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SENSITIVITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FIELD_GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENT_VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_FIELD_DEFINITIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_DEFINITIONS_FIELD_GROUPS_FIELD_GROUP_ID",
                        column: x => x.FIELD_GROUP_ID,
                        principalTable: "FIELD_GROUPS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FIELD_VERSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONFIG_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    PLACEHOLDER_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PLACEHOLDER_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_FIELD_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_VERSIONS_FIELD_DEFINITIONS_FIELD_DEFINITION_ID",
                        column: x => x.FIELD_DEFINITION_ID,
                        principalTable: "FIELD_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FIELD_OPTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_OPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_OPTIONS_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FIELD_VISIBILITY_RULES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RULE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPRESSION_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_FIELD_VISIBILITY_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FIELD_VISIBILITY_RULES_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ENTITY_FIELD_VALUES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    OWNER_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE_TEXT = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    VALUE_NUMBER = table.Column<decimal>(type: "DECIMAL(18,6)", precision: 18, scale: 6, nullable: true),
                    VALUE_BOOLEAN = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    VALUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VALUE_OPTION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ENTITY_FIELD_VALUES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_DEFINITIONS_FIELD_DEFINITION_ID",
                        column: x => x.FIELD_DEFINITION_ID,
                        principalTable: "FIELD_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_OPTIONS_VALUE_OPTION_ID",
                        column: x => x.VALUE_OPTION_ID,
                        principalTable: "FIELD_OPTIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ENTITY_FIELD_VALUES_FIELD_VERSIONS_FIELD_VERSION_ID",
                        column: x => x.FIELD_VERSION_ID,
                        principalTable: "FIELD_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_FIELD_DEFINITION_ID",
                table: "ENTITY_FIELD_VALUES",
                column: "FIELD_DEFINITION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_FIELD_VERSION_ID",
                table: "ENTITY_FIELD_VALUES",
                column: "FIELD_VERSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_TENANT_ID",
                table: "ENTITY_FIELD_VALUES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_TENANT_ID_ENTITY_TYPE_KEY_OWNER_ENTITY_ID_FIELD_DEFINITION_ID",
                table: "ENTITY_FIELD_VALUES",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "OWNER_ENTITY_ID", "FIELD_DEFINITION_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_VALUE_OPTION_ID",
                table: "ENTITY_FIELD_VALUES",
                column: "VALUE_OPTION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EXTENSIBLE_ENTITY_TYPES_KEY",
                table: "EXTENSIBLE_ENTITY_TYPES",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_FIELD_GROUP_ID",
                table: "FIELD_DEFINITIONS",
                column: "FIELD_GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_TENANT_ID",
                table: "FIELD_DEFINITIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_DEFINITIONS_TENANT_ID_ENTITY_TYPE_KEY_STABLE_KEY",
                table: "FIELD_DEFINITIONS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "STABLE_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID",
                table: "FIELD_GROUPS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_GROUPS_TENANT_ID_ENTITY_TYPE_KEY",
                table: "FIELD_GROUPS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_FIELD_VERSION_ID_KEY",
                table: "FIELD_OPTIONS",
                columns: new[] { "FIELD_VERSION_ID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_OPTIONS_TENANT_ID",
                table: "FIELD_OPTIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_FIELD_DEFINITION_ID_STATUS",
                table: "FIELD_VERSIONS",
                columns: new[] { "FIELD_DEFINITION_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_FIELD_DEFINITION_ID_VERSION_NUMBER",
                table: "FIELD_VERSIONS",
                columns: new[] { "FIELD_DEFINITION_ID", "VERSION_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VERSIONS_TENANT_ID",
                table: "FIELD_VERSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VISIBILITY_RULES_FIELD_VERSION_ID_PRIORITY",
                table: "FIELD_VISIBILITY_RULES",
                columns: new[] { "FIELD_VERSION_ID", "PRIORITY" });

            migrationBuilder.CreateIndex(
                name: "IX_FIELD_VISIBILITY_RULES_TENANT_ID",
                table: "FIELD_VISIBILITY_RULES",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropTable(
                name: "EXTENSIBLE_ENTITY_TYPES");

            migrationBuilder.DropTable(
                name: "FIELD_VISIBILITY_RULES");

            migrationBuilder.DropTable(
                name: "FIELD_OPTIONS");

            migrationBuilder.DropTable(
                name: "FIELD_VERSIONS");

            migrationBuilder.DropTable(
                name: "FIELD_DEFINITIONS");

            migrationBuilder.DropTable(
                name: "FIELD_GROUPS");
        }
    }
}
