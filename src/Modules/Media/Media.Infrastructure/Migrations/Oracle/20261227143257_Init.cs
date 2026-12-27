using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "MEDIA");

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    OPERATION = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "MEDIA",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                });

            migrationBuilder.CreateTable(
                name: "MEDIA_FOLDERS",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    PARENT_FOLDER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_MEDIA_FOLDERS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MEDIA_FOLDERS_MEDIA_FOLDERS_PARENT_FOLDER_ID",
                        column: x => x.PARENT_FOLDER_ID,
                        principalSchema: "MEDIA",
                        principalTable: "MEDIA_FOLDERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MEDIAS",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_MEDIAS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "MEDIA_FILES",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FILE_NAME = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    CONTENT_TYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SIZE = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    STORAGE_PATH = table.Column<string>(type: "VARCHAR2(1024)", maxLength: 1024, nullable: false),
                    PUBLIC_URL = table.Column<string>(type: "VARCHAR2(2048)", maxLength: 2048, nullable: false),
                    FOLDER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    OWNER_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_MEDIA_FILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MEDIA_FILES_MEDIA_FOLDERS_FOLDER_ID",
                        column: x => x.FOLDER_ID,
                        principalSchema: "MEDIA",
                        principalTable: "MEDIA_FOLDERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "MEDIA_ACCESS_GRANTS",
                schema: "MEDIA",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MEDIA_FILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_TO_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_MEDIA_ACCESS_GRANTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MEDIA_ACCESS_GRANTS_MEDIA_FILES_MEDIA_FILE_ID",
                        column: x => x.MEDIA_FILE_ID,
                        principalSchema: "MEDIA",
                        principalTable: "MEDIA_FILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "MEDIA",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "MEDIA",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_InboxMessages_ProcessedOn",
                schema: "MEDIA",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_GRANTED_TO_USER_ID_MEDIA_FILE_ID",
                schema: "MEDIA",
                table: "MEDIA_ACCESS_GRANTS",
                columns: new[] { "GRANTED_TO_USER_ID", "MEDIA_FILE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_MEDIA_FILE_ID",
                schema: "MEDIA",
                table: "MEDIA_ACCESS_GRANTS",
                column: "MEDIA_FILE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_TENANT_ID",
                schema: "MEDIA",
                table: "MEDIA_ACCESS_GRANTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FILES_FOLDER_ID",
                schema: "MEDIA",
                table: "MEDIA_FILES",
                column: "FOLDER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FILES_OWNER_ENTITY_TYPE_KEY_OWNER_ENTITY_ID",
                schema: "MEDIA",
                table: "MEDIA_FILES",
                columns: new[] { "OWNER_ENTITY_TYPE_KEY", "OWNER_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FILES_TENANT_ID",
                schema: "MEDIA",
                table: "MEDIA_FILES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FOLDERS_PARENT_FOLDER_ID",
                schema: "MEDIA",
                table: "MEDIA_FOLDERS",
                column: "PARENT_FOLDER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FOLDERS_TENANT_ID",
                schema: "MEDIA",
                table: "MEDIA_FOLDERS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIAS_TENANT_ID",
                schema: "MEDIA",
                table: "MEDIAS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_OutboxMessages_ProcessedOn",
                schema: "MEDIA",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "MEDIA_ACCESS_GRANTS",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "MEDIAS",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "MEDIA_FILES",
                schema: "MEDIA");

            migrationBuilder.DropTable(
                name: "MEDIA_FOLDERS",
                schema: "MEDIA");
        }
    }
}
