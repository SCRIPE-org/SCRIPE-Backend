using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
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
                name: "custom_field_encryption_audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_key_version = table.Column<int>(type: "integer", nullable: false),
                    actor_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_custom_field_encryption_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "custom_field_migration_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    from_platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    to_platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    from_tenant_version = table.Column<int>(type: "integer", nullable: false),
                    to_tenant_version = table.Column<int>(type: "integer", nullable: false),
                    total_records = table.Column<int>(type: "integer", nullable: false),
                    processed_records = table.Column<int>(type: "integer", nullable: false),
                    failed_records = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_custom_field_migration_sessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "custom_field_tenant_encryption_keys",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    active_version = table.Column<int>(type: "integer", nullable: false),
                    encrypted_tenant_secret = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    provider_type = table.Column<int>(type: "integer", nullable: false),
                    external_key_arn = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    last_rotated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_rotated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_custom_field_tenant_encryption_keys", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_actor_id_timestamp",
                table: "custom_field_encryption_audit_logs",
                columns: new[] { "actor_id", "timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_tenant_id",
                table: "custom_field_encryption_audit_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_tenant_id_field_definiti~",
                table: "custom_field_encryption_audit_logs",
                columns: new[] { "tenant_id", "field_definition_id", "timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_started_at",
                table: "custom_field_migration_sessions",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_tenant_id",
                table: "custom_field_migration_sessions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_tenant_id_status",
                table: "custom_field_migration_sessions",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_code",
                table: "custom_field_tenant_encryption_keys",
                column: "tenant_code");

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_id",
                table: "custom_field_tenant_encryption_keys",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_id_status",
                table: "custom_field_tenant_encryption_keys",
                columns: new[] { "tenant_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "custom_field_encryption_audit_logs");

            migrationBuilder.DropTable(
                name: "custom_field_migration_sessions");

            migrationBuilder.DropTable(
                name: "custom_field_tenant_encryption_keys");
        }
    }
}
