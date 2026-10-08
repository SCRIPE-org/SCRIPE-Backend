using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCustomFieldsEncryption type.
    /// </summary>
    public partial class AddCustomFieldsEncryption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    FIELD_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TENANT_KEY_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTOR_ID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    IP_ADDRESS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    USER_AGENT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    TIMESTAMP = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    FROM_PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_PLATFORM_KEY_ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FROM_TENANT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_TENANT_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROCESSED_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FAILED_RECORDS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    COMPLETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ERROR_MESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_MIGRATION_SESSIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANT_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ACTIVE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENCRYPTED_TENANT_SECRET = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PROVIDER_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXTERNAL_KEY_ARN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    LAST_ROTATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_ROTATED_BY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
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
                    table.PrimaryKey("PK_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_ACTOR_ID_TIMESTAMP",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                columns: new[] { "ACTOR_ID", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_TENANT_ID",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS_TENANT_ID_FIELD_DEFINITION_ID_TIMESTAMP",
                table: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS",
                columns: new[] { "TENANT_ID", "FIELD_DEFINITION_ID", "TIMESTAMP" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_STARTED_AT",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                column: "STARTED_AT");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_TENANT_ID",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_MIGRATION_SESSIONS_TENANT_ID_STATUS",
                table: "CUSTOM_FIELD_MIGRATION_SESSIONS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_CODE",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                column: "TENANT_CODE");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_ID",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS_TENANT_ID_STATUS",
                table: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS",
                columns: new[] { "TENANT_ID", "STATUS" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_ENCRYPTION_AUDIT_LOGS");

            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_MIGRATION_SESSIONS");

            migrationBuilder.DropTable(
                name: "CUSTOM_FIELD_TENANT_ENCRYPTION_KEYS");
        }
    }
}
