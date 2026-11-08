using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSovereignAccountWorld : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "active_branch_name",
                schema: "identity",
                table: "admins",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bio",
                schema: "identity",
                table: "admins",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "club_affiliation",
                schema: "identity",
                table: "admins",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "coaching_licenses_json",
                schema: "identity",
                table: "admins",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_available_for_operations",
                schema: "identity",
                table: "admins",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "staff_code",
                schema: "identity",
                table: "admins",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tactical_philosophy_json",
                schema: "identity",
                table: "admins",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "admin_credentials",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    issuing_body = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    credential_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    certificate_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    issued_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    verification_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    attachment_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    stadium_zones_json = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_admin_credentials", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_credentials_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_delegations",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    principal_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    delegate_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    delegate_display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    delegation_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    granted_scopes_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    justification = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    starts_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_admin_delegations", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_delegations_admins_principal_admin_id",
                        column: x => x.principal_admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_devices",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    device_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    device_category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    platform_os = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    hardware_fingerprint = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    posture_score = table.Column<int>(type: "integer", nullable: false),
                    is_trusted = table.Column<bool>(type: "boolean", nullable: false),
                    last_offline_sync_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    offline_packages_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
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
                    table.PrimaryKey("PK_admin_devices", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_devices_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_preferences",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    schema_version = table.Column<int>(type: "integer", nullable: false),
                    theme_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    accent_hue = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    interface_density = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    privacy_blur_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    sunlight_mode_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    color_blind_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reduced_motion_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    aria_verbosity = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    typography_scale = table.Column<int>(type: "integer", nullable: false),
                    language_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    operating_timezone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    numeral_system = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    calendar_system = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    first_day_of_week = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    telemetry_unit_system = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    tactical_identity_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ai_copilot_persona_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    notification_matrix_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    launchpad_hotkeys_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    saved_presets_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    expense_ledger_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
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
                    table.PrimaryKey("PK_admin_preferences", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_preferences_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_security_profiles",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    duress_pin_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    travel_shield_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    travel_shield_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    allowed_cidrs_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    signing_key_public_pem = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    signing_pin_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    digital_seal_svg = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    encrypted_vault_ciphertext = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    cal_dav_feed_token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    support_verification_pin = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    support_pin_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    succession_custodian_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ai_telemetry_consent_enabled = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_admin_security_profiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_security_profiles_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_ssh_keys",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    key_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    public_key_material = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    fingerprint_sha256 = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    last_used_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_admin_ssh_keys", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_ssh_keys_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "admin_webhooks",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    target_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    secret_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    subscribed_events_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    last_delivery_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_delivery_status_code = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_admin_webhooks", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_webhooks_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "personal_access_tokens",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    token_prefix = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    scopes_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    last_used_ip = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_personal_access_tokens", x => x.id);
                    table.ForeignKey(
                        name: "FK_personal_access_tokens_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_admin_credentials_admin_id",
                schema: "identity",
                table: "admin_credentials",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_credentials_admin_id_category",
                schema: "identity",
                table: "admin_credentials",
                columns: new[] { "admin_id", "category" });

            migrationBuilder.CreateIndex(
                name: "IX_admin_credentials_tenant_id",
                schema: "identity",
                table: "admin_credentials",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_delegations_delegate_admin_id",
                schema: "identity",
                table: "admin_delegations",
                column: "delegate_admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_delegations_principal_admin_id",
                schema: "identity",
                table: "admin_delegations",
                column: "principal_admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_delegations_tenant_id",
                schema: "identity",
                table: "admin_delegations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_devices_admin_id",
                schema: "identity",
                table: "admin_devices",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_devices_tenant_id",
                schema: "identity",
                table: "admin_devices",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_preferences_admin_id",
                schema: "identity",
                table: "admin_preferences",
                column: "admin_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_admin_preferences_tenant_id",
                schema: "identity",
                table: "admin_preferences",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_security_profiles_admin_id",
                schema: "identity",
                table: "admin_security_profiles",
                column: "admin_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_admin_security_profiles_tenant_id",
                schema: "identity",
                table: "admin_security_profiles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_ssh_keys_admin_id",
                schema: "identity",
                table: "admin_ssh_keys",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_ssh_keys_tenant_id",
                schema: "identity",
                table: "admin_ssh_keys",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_webhooks_admin_id",
                schema: "identity",
                table: "admin_webhooks",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_webhooks_tenant_id",
                schema: "identity",
                table: "admin_webhooks",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_personal_access_tokens_admin_id",
                schema: "identity",
                table: "personal_access_tokens",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_personal_access_tokens_tenant_id",
                schema: "identity",
                table: "personal_access_tokens",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_personal_access_tokens_token_hash",
                schema: "identity",
                table: "personal_access_tokens",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admin_credentials",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_delegations",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_devices",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_preferences",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_security_profiles",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_ssh_keys",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "admin_webhooks",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "personal_access_tokens",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "active_branch_name",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "bio",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "club_affiliation",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "coaching_licenses_json",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "is_available_for_operations",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "staff_code",
                schema: "identity",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "tactical_philosophy_json",
                schema: "identity",
                table: "admins");
        }
    }
}
