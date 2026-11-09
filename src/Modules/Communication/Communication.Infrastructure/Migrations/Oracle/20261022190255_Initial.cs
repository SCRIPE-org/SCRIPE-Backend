using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Communication.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "COMMUNICATION");

            migrationBuilder.CreateTable(
                name: "CHANNEL_CONFIGURATIONS",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANNEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROVIDER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CONFIGURATION_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_TESTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TEST_STATUS = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_CHANNEL_CONFIGURATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "COMMUNICATION",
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
                name: "MESSAGE_TEMPLATES",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CHANNEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    BODY = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: false),
                    LANGUAGE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    PLACEHOLDER_SCHEMA = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    DESIGN_VARIABLES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    TAGS = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    USAGE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_MESSAGE_TEMPLATES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "COMMUNICATION",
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
                name: "SENT_EMAIL_LOGS",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TO = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SUBJECT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BODY = table.Column<string>(type: "CLOB", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SCHEDULED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    SENT_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEMPLATE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    RECIPIENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RECIPIENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CC = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    BCC = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ORIGINAL_EMAIL_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTACHMENTS = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SENDER_ROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_SENT_EMAIL_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "SENT_SMS_LOGS",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PHONE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    MESSAGE = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    DELIVERY_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DELIVERED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    FAILURE_REASON = table.Column<string>(type: "CLOB", nullable: true),
                    CORRELATION_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_SENT_SMS_LOGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "MESSAGE_TEMPLATE_VERSIONS",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEMPLATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    BODY_HTML = table.Column<string>(type: "CLOB", nullable: true),
                    BODY_TEXT = table.Column<string>(type: "CLOB", nullable: true),
                    VARIABLES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    PUBLISHED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_IMMUTABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_MESSAGE_TEMPLATE_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MESSAGE_TEMPLATE_VERSIONS_MESSAGE_TEMPLATES_TEMPLATE_ID",
                        column: x => x.TEMPLATE_ID,
                        principalSchema: "COMMUNICATION",
                        principalTable: "MESSAGE_TEMPLATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DELIVERY_ATTEMPTS",
                schema: "COMMUNICATION",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SENT_EMAIL_LOG_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATTEMPT_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ATTEMPTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RESULT_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    RESULT_MESSAGE = table.Column<string>(type: "CLOB", nullable: true),
                    IS_SUCCESSFUL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_DELIVERY_ATTEMPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DELIVERY_ATTEMPTS_SENT_EMAIL_LOGS_SENT_EMAIL_LOG_ID",
                        column: x => x.SENT_EMAIL_LOG_ID,
                        principalSchema: "COMMUNICATION",
                        principalTable: "SENT_EMAIL_LOGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CHANNEL_CONFIGURATIONS_TENANT_ID_CHANNEL",
                schema: "COMMUNICATION",
                table: "CHANNEL_CONFIGURATIONS",
                columns: new[] { "TENANT_ID", "CHANNEL" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_DELIVERY_ATTEMPTS_SENT_EMAIL_LOG_ID",
                schema: "COMMUNICATION",
                table: "DELIVERY_ATTEMPTS",
                column: "SENT_EMAIL_LOG_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNICATION_InboxMessages_ProcessedOn",
                schema: "COMMUNICATION",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGE_TEMPLATE_VERSIONS_TEMPLATE_ID",
                schema: "COMMUNICATION",
                table: "MESSAGE_TEMPLATE_VERSIONS",
                column: "TEMPLATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MESSAGE_TEMPLATES_KEY_LANGUAGE_TENANT_ID",
                schema: "COMMUNICATION",
                table: "MESSAGE_TEMPLATES",
                columns: new[] { "KEY", "LANGUAGE", "TENANT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_COMMUNICATION_OutboxMessages_ProcessedOn",
                schema: "COMMUNICATION",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SENT_SMS_LOGS_SENT_AT",
                schema: "COMMUNICATION",
                table: "SENT_SMS_LOGS",
                column: "SENT_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SENT_SMS_LOGS_TENANT_ID",
                schema: "COMMUNICATION",
                table: "SENT_SMS_LOGS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CHANNEL_CONFIGURATIONS", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "DELIVERY_ATTEMPTS", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "MESSAGE_TEMPLATE_VERSIONS", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "SENT_SMS_LOGS", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "SENT_EMAIL_LOGS", schema: "COMMUNICATION");

            migrationBuilder.DropTable(name: "MESSAGE_TEMPLATES", schema: "COMMUNICATION");
        }
    }
}
