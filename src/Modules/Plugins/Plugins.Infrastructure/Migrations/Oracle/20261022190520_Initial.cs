using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "PLUGINS");

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "PLUGINS",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_DEFINITIONS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    TIER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEVELOPER_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MANIFEST_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ICON_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SCREENSHOTS_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    COLOR_HUE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    COLOR_CHROMA = table.Column<double>(type: "BINARY_DOUBLE", nullable: true),
                    WORKSPACE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ASSEMBLY_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    ENTRY_POINT_TYPE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    BASE_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    FRONTEND_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    WEBHOOK_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_DEFINITIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_VERSIONS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RELEASE_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RELEASE_NOTES_AR = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    MANIFEST_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    IS_LATEST = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    RELEASED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_VERSIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                        column: x => x.PLUGIN_DEFINITION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_INSTALLATIONS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SETTINGS_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    INSTALLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    INSTALLED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LAST_HEALTH_CHECK_AT = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    HEALTH_CHECK_PASSING = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CONSECUTIVE_HEALTH_CHECK_FAILS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_INSTALLATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITIONS_PLUGIN_DEFINITION_ID",
                        column: x => x.PLUGIN_DEFINITION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_DEFINITIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PLUGIN_INSTALLATIONS_PLUGIN_VERSIONS_PLUGIN_VERSION_ID",
                        column: x => x.PLUGIN_VERSION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_API_KEYS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_INSTALLATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    KEY_PREFIX = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_USED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_API_KEYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_API_KEYS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                        column: x => x.PLUGIN_INSTALLATION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_INSTALLATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_DATA_STORES",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_INSTALLATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAMESPACE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    VALUE_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    VALUE_SIZE_BYTES = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_DATA_STORES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_DATA_STORES_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                        column: x => x.PLUGIN_INSTALLATION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_INSTALLATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_EXECUTION_LOGS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_INSTALLATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENDPOINT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    HTTP_METHOD = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    HTTP_STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    DURATION_MS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_SUCCESS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    EXECUTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_EXECUTION_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                        column: x => x.PLUGIN_INSTALLATION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_INSTALLATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_PERMISSION_GRANTS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_INSTALLATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERMISSION = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_PERMISSION_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                        column: x => x.PLUGIN_INSTALLATION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_INSTALLATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                schema: "PLUGINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_INSTALLATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EVENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CALLBACK_URL = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLUGIN_WEBHOOK_SUBSCRIPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATIONS_PLUGIN_INSTALLATION_ID",
                        column: x => x.PLUGIN_INSTALLATION_ID,
                        principalSchema: "PLUGINS",
                        principalTable: "PLUGIN_INSTALLATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGINS_InboxMessages_ProcessedOn",
                schema: "PLUGINS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGINS_OutboxMessages_ProcessedOn",
                schema: "PLUGINS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_API_KEYS_KEY_HASH",
                schema: "PLUGINS",
                table: "PLUGIN_API_KEYS",
                column: "KEY_HASH",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_API_KEYS_PLUGIN_INSTALLATION_ID_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_API_KEYS",
                columns: new[] { "PLUGIN_INSTALLATION_ID", "TENANT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DATA_STORES_PLUGIN_INSTALLATION_ID_NAMESPACE_KEY",
                schema: "PLUGINS",
                table: "PLUGIN_DATA_STORES",
                columns: new[] { "PLUGIN_INSTALLATION_ID", "NAMESPACE", "KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DATA_STORES_TENANT_ID_PLUGIN_INSTALLATION_ID",
                schema: "PLUGINS",
                table: "PLUGIN_DATA_STORES",
                columns: new[] { "TENANT_ID", "PLUGIN_INSTALLATION_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DEFINITIONS_DEVELOPER_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_DEFINITIONS",
                column: "DEVELOPER_TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DEFINITIONS_KEY",
                schema: "PLUGINS",
                table: "PLUGIN_DEFINITIONS",
                column: "KEY",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DEFINITIONS_STATUS",
                schema: "PLUGINS",
                table: "PLUGIN_DEFINITIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_DEFINITIONS_TIER",
                schema: "PLUGINS",
                table: "PLUGIN_DEFINITIONS",
                column: "TIER"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_EXECUTION_LOGS_PLUGIN_INSTALLATION_ID_EXECUTED_AT",
                schema: "PLUGINS",
                table: "PLUGIN_EXECUTION_LOGS",
                columns: new[] { "PLUGIN_INSTALLATION_ID", "EXECUTED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_EXECUTION_LOGS_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_EXECUTION_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_INSTALLATIONS_PLUGIN_DEFINITION_ID",
                schema: "PLUGINS",
                table: "PLUGIN_INSTALLATIONS",
                column: "PLUGIN_DEFINITION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_INSTALLATIONS_PLUGIN_VERSION_ID",
                schema: "PLUGINS",
                table: "PLUGIN_INSTALLATIONS",
                column: "PLUGIN_VERSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_INSTALLATIONS_STATUS",
                schema: "PLUGINS",
                table: "PLUGIN_INSTALLATIONS",
                column: "STATUS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_INSTALLATIONS_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_INSTALLATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_INSTALLATIONS_TENANT_ID_PLUGIN_DEFINITION_ID",
                schema: "PLUGINS",
                table: "PLUGIN_INSTALLATIONS",
                columns: new[] { "TENANT_ID", "PLUGIN_DEFINITION_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_PERMISSION_GRANTS_PLUGIN_INSTALLATION_ID_PERMISSION",
                schema: "PLUGINS",
                table: "PLUGIN_PERMISSION_GRANTS",
                columns: new[] { "PLUGIN_INSTALLATION_ID", "PERMISSION" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_PERMISSION_GRANTS_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_PERMISSION_GRANTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_IS_LATEST",
                schema: "PLUGINS",
                table: "PLUGIN_VERSIONS",
                columns: new[] { "PLUGIN_DEFINITION_ID", "IS_LATEST" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_VERSIONS_PLUGIN_DEFINITION_ID_VERSION",
                schema: "PLUGINS",
                table: "PLUGIN_VERSIONS",
                columns: new[] { "PLUGIN_DEFINITION_ID", "VERSION" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_PLUGIN_INSTALLATION_ID_EVENT_TYPE",
                schema: "PLUGINS",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                columns: new[] { "PLUGIN_INSTALLATION_ID", "EVENT_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLUGIN_WEBHOOK_SUBSCRIPTIONS_TENANT_ID",
                schema: "PLUGINS",
                table: "PLUGIN_WEBHOOK_SUBSCRIPTIONS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_API_KEYS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_DATA_STORES", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_EXECUTION_LOGS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_PERMISSION_GRANTS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_WEBHOOK_SUBSCRIPTIONS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_INSTALLATIONS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_VERSIONS", schema: "PLUGINS");

            migrationBuilder.DropTable(name: "PLUGIN_DEFINITIONS", schema: "PLUGINS");
        }
    }
}
