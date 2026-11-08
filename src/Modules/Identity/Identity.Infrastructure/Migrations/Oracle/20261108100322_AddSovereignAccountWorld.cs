using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddSovereignAccountWorld : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identity");

            migrationBuilder.AddColumn<string>(
                name: "ACTIVE_BRANCH_NAME",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BIO",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CLUB_AFFILIATION",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "COACHING_LICENSES_JSON",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IS_AVAILABLE_FOR_OPERATIONS",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "STAFF_CODE",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TACTICAL_PHILOSOPHY_JSON",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ADMIN_CREDENTIALS",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    ISSUING_BODY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CREDENTIAL_TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CERTIFICATE_NUMBER = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISSUED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VERIFICATION_STATUS = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    ATTACHMENT_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    STADIUM_ZONES_JSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_CREDENTIALS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_CREDENTIALS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_DELEGATIONS",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRINCIPAL_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DELEGATION_TYPE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    GRANTED_SCOPES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    JUSTIFICATION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    STARTS_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_ADMIN_DELEGATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_DELEGATIONS_ADMINS_PRINCIPAL_ADMIN_ID",
                        column: x => x.PRINCIPAL_ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_DEVICES",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEVICE_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DEVICE_CATEGORY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PLATFORM_OS = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    HARDWARE_FINGERPRINT = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    POSTURE_SCORE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_TRUSTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LAST_OFFLINE_SYNC_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    OFFLINE_PACKAGES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_DEVICES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_DEVICES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_PREFERENCES",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    THEME_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    ACCENT_HUE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    INTERFACE_DENSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    PRIVACY_BLUR_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SUNLIGHT_MODE_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COLOR_BLIND_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    REDUCED_MOTION_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ARIA_VERBOSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    TYPOGRAPHY_SCALE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LANGUAGE_CODE = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    OPERATING_TIMEZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    NUMERAL_SYSTEM = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    CALENDAR_SYSTEM = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    FIRST_DAY_OF_WEEK = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    TELEMETRY_UNIT_SYSTEM = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    TACTICAL_IDENTITY_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    AI_COPILOT_PERSONA_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    NOTIFICATION_MATRIX_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    LAUNCHPAD_HOTKEYS_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    SAVED_PRESETS_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    EXPENSE_LEDGER_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_PREFERENCES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_PREFERENCES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_SECURITY_PROFILES",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DURESS_PIN_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    TRAVEL_SHIELD_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRAVEL_SHIELD_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ALLOWED_CIDRS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    SIGNING_KEY_PUBLIC_PEM = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SIGNING_PIN_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    DIGITAL_SEAL_SVG = table.Column<string>(type: "CLOB", maxLength: 8000, nullable: true),
                    ENCRYPTED_VAULT_CIPHERTEXT = table.Column<string>(type: "CLOB", maxLength: 8000, nullable: true),
                    CAL_DAV_FEED_TOKEN_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    SUPPORT_VERIFICATION_PIN = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: true),
                    SUPPORT_PIN_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUCCESSION_CUSTODIAN_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AI_TELEMETRY_CONSENT_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ADMIN_SECURITY_PROFILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_SECURITY_PROFILES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_SSH_KEYS",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    KEY_TYPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    PUBLIC_KEY_MATERIAL = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    FINGERPRINT_SHA256 = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    LAST_USED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_ADMIN_SSH_KEYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_SSH_KEYS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_WEBHOOKS",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    TARGET_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SECRET_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    SUBSCRIBED_EVENTS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    LAST_DELIVERY_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_DELIVERY_STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: true),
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
                    table.PrimaryKey("PK_ADMIN_WEBHOOKS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_WEBHOOKS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PERSONAL_ACCESS_TOKENS",
                schema: "identity",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TOKEN_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    TOKEN_PREFIX = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    SCOPES_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_USED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_REASON = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: true),
                    LAST_USED_IP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PERSONAL_ACCESS_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PERSONAL_ACCESS_TOKENS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_CREDENTIALS_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_CREDENTIALS",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_CREDENTIALS_ADMIN_ID_CATEGORY",
                schema: "identity",
                table: "ADMIN_CREDENTIALS",
                columns: new[] { "ADMIN_ID", "CATEGORY" });

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_CREDENTIALS_TENANT_ID",
                schema: "identity",
                table: "ADMIN_CREDENTIALS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_DELEGATE_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_DELEGATIONS",
                column: "DELEGATE_ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_PRINCIPAL_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_DELEGATIONS",
                column: "PRINCIPAL_ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_TENANT_ID",
                schema: "identity",
                table: "ADMIN_DELEGATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DEVICES_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_DEVICES",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DEVICES_TENANT_ID",
                schema: "identity",
                table: "ADMIN_DEVICES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PREFERENCES_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                column: "ADMIN_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PREFERENCES_TENANT_ID",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SECURITY_PROFILES_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_SECURITY_PROFILES",
                column: "ADMIN_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SECURITY_PROFILES_TENANT_ID",
                schema: "identity",
                table: "ADMIN_SECURITY_PROFILES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SSH_KEYS_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_SSH_KEYS",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SSH_KEYS_TENANT_ID",
                schema: "identity",
                table: "ADMIN_SSH_KEYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WEBHOOKS_ADMIN_ID",
                schema: "identity",
                table: "ADMIN_WEBHOOKS",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_WEBHOOKS_TENANT_ID",
                schema: "identity",
                table: "ADMIN_WEBHOOKS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_ADMIN_ID",
                schema: "identity",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TENANT_ID",
                schema: "identity",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TOKEN_HASH",
                schema: "identity",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TOKEN_HASH",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMIN_CREDENTIALS",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_DELEGATIONS",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_DEVICES",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_PREFERENCES",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_SECURITY_PROFILES",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_SSH_KEYS",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ADMIN_WEBHOOKS",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "PERSONAL_ACCESS_TOKENS",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "ACTIVE_BRANCH_NAME",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "BIO",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "CLUB_AFFILIATION",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "COACHING_LICENSES_JSON",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "IS_AVAILABLE_FOR_OPERATIONS",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "STAFF_CODE",
                schema: "IDENTITY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "TACTICAL_PHILOSOPHY_JSON",
                schema: "IDENTITY",
                table: "ADMINS");
        }
    }
}
