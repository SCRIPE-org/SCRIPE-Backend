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
            migrationBuilder.EnsureSchema(name: "IDENTITY");

            migrationBuilder.AddColumn<string>(
                name: "ACTIVE_BRANCH_NAME",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "BIO",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "CLUB_AFFILIATION",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(150)",
                maxLength: 150,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_AVAILABLE_FOR_OPERATIONS",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "STAFF_CODE",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_DELEGATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRINCIPAL_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DELEGATE_DISPLAY_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    DELEGATION_TYPE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    GRANTED_SCOPES_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    JUSTIFICATION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    STARTS_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_ADMIN_DELEGATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_DELEGATIONS_ADMINS_PRINCIPAL_ADMIN_ID",
                        column: x => x.PRINCIPAL_ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_PREFERENCES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    THEME_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ACCENT_HUE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    INTERFACE_DENSITY = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    PRIVACY_BLUR_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REDUCED_MOTION_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ARIA_VERBOSITY = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    TYPOGRAPHY_SCALE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LANGUAGE_CODE = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    OPERATING_TIMEZONE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    NUMERAL_SYSTEM = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CALENDAR_SYSTEM = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    FIRST_DAY_OF_WEEK = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    TOAST_POSITION = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false,
                        defaultValue: "top-right"
                    ),
                    NOTIFICATION_MATRIX_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    LAUNCHPAD_HOTKEYS_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SAVED_PRESETS_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_ADMIN_PREFERENCES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_PREFERENCES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ADMIN_SECURITY_PROFILES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOWED_CIDRS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    SUPPORT_VERIFICATION_PIN = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    SUPPORT_PIN_EXPIRES_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    SUCCESSION_CUSTODIAN_ADMIN_ID = table.Column<Guid>(
                        type: "RAW(16)",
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
                    table.PrimaryKey("PK_ADMIN_SECURITY_PROFILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMIN_SECURITY_PROFILES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PERSONAL_ACCESS_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TOKEN_HASH = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    TOKEN_PREFIX = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    SCOPES_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_USED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_REASON = table.Column<string>(
                        type: "VARCHAR2(250)",
                        maxLength: 250,
                        nullable: true
                    ),
                    LAST_USED_IP = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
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
                    table.PrimaryKey("PK_PERSONAL_ACCESS_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PERSONAL_ACCESS_TOKENS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_DELEGATE_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_DELEGATIONS",
                column: "DELEGATE_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_PRINCIPAL_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_DELEGATIONS",
                column: "PRINCIPAL_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DELEGATIONS_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_DELEGATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PREFERENCES_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES",
                column: "ADMIN_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_PREFERENCES_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_PREFERENCES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SECURITY_PROFILES_ADMIN_ID",
                schema: "IDENTITY",
                table: "ADMIN_SECURITY_PROFILES",
                column: "ADMIN_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_SECURITY_PROFILES_TENANT_ID",
                schema: "IDENTITY",
                table: "ADMIN_SECURITY_PROFILES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_ADMIN_ID",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TENANT_ID",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PERSONAL_ACCESS_TOKENS_TOKEN_HASH",
                schema: "IDENTITY",
                table: "PERSONAL_ACCESS_TOKENS",
                column: "TOKEN_HASH",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ADMIN_DELEGATIONS", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMIN_PREFERENCES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "ADMIN_SECURITY_PROFILES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "PERSONAL_ACCESS_TOKENS", schema: "IDENTITY");

            migrationBuilder.DropColumn(
                name: "ACTIVE_BRANCH_NAME",
                schema: "IDENTITY",
                table: "ADMINS"
            );

            migrationBuilder.DropColumn(name: "BIO", schema: "IDENTITY", table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "CLUB_AFFILIATION",
                schema: "IDENTITY",
                table: "ADMINS"
            );

            migrationBuilder.DropColumn(
                name: "IS_AVAILABLE_FOR_OPERATIONS",
                schema: "IDENTITY",
                table: "ADMINS"
            );

            migrationBuilder.DropColumn(name: "STAFF_CODE", schema: "IDENTITY", table: "ADMINS");
        }
    }
}
