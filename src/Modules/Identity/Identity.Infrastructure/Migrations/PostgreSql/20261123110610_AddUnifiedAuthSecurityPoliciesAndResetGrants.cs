using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddUnifiedAuthSecurityPoliciesAndResetGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "account_setup_token_failed_attempts",
                schema: "identity",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "password_last_changed",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "check_breached_passwords",
                schema: "identity",
                table: "tenant_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "password_history_count",
                schema: "identity",
                table: "tenant_settings",
                type: "integer",
                nullable: false,
                defaultValue: 5
            );

            migrationBuilder.AddColumn<bool>(
                name: "password_require_lowercase",
                schema: "identity",
                table: "tenant_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "absolute_expires_at",
                schema: "identity",
                table: "refresh_tokens",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "account_setup_token_failed_attempts",
                schema: "identity",
                table: "admins",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "password_histories",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    principal_type = table.Column<int>(type: "integer", nullable: false),
                    principal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    password_hash = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    recorded_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_histories", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "password_reset_tokens",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    normalized_email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    token_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    purpose = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    scoped_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    allowed_tenant_ids_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    source_credential_id = table.Column<Guid>(type: "uuid", nullable: true),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    failed_attempts = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 0
                    ),
                    is_consumed = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    consumed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_reset_tokens", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdHist_Principal_RecAt",
                schema: "identity",
                table: "password_histories",
                columns: new[] { "principal_type", "principal_id", "recorded_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Email_State",
                schema: "identity",
                table: "password_reset_tokens",
                columns: new[] { "normalized_email", "purpose", "is_consumed", "expires_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Expires",
                schema: "identity",
                table: "password_reset_tokens",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Hash",
                schema: "identity",
                table: "password_reset_tokens",
                column: "token_hash",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "password_histories", schema: "identity");

            migrationBuilder.DropTable(name: "password_reset_tokens", schema: "identity");

            migrationBuilder.DropColumn(
                name: "account_setup_token_failed_attempts",
                schema: "identity",
                table: "users"
            );

            migrationBuilder.DropColumn(
                name: "password_last_changed",
                schema: "identity",
                table: "users"
            );

            migrationBuilder.DropColumn(
                name: "check_breached_passwords",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "password_history_count",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "password_require_lowercase",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "absolute_expires_at",
                schema: "identity",
                table: "refresh_tokens"
            );

            migrationBuilder.DropColumn(
                name: "account_setup_token_failed_attempts",
                schema: "identity",
                table: "admins"
            );
        }
    }
}
