using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddUnifiedAuthSecurityPoliciesAndResetGrants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS",
                schema: "IDENTITY",
                table: "USERS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "PASSWORD_LAST_CHANGED",
                schema: "IDENTITY",
                table: "USERS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "CHECK_BREACHED_PASSWORDS",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "PASSWORD_HISTORY_COUNT",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 5
            );

            migrationBuilder.AddColumn<bool>(
                name: "PASSWORD_REQUIRE_LOWERCASE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ABSOLUTE_EXPIRES_AT",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "PASSWORD_HISTORIES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRINCIPAL_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PRINCIPAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PASSWORD_HASH = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_PASSWORD_HISTORIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PASSWORD_RESET_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NORMALIZED_EMAIL = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    TOKEN_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PURPOSE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    SCOPED_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOWED_TENANT_IDS_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    SOURCE_CREDENTIAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXPIRES_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    FAILED_ATTEMPTS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 0
                    ),
                    IS_CONSUMED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    CONSUMED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PASSWORD_RESET_TOKENS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdHist_Principal_RecAt",
                schema: "IDENTITY",
                table: "PASSWORD_HISTORIES",
                columns: new[] { "PRINCIPAL_TYPE", "PRINCIPAL_ID", "RECORDED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Email_State",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                columns: new[] { "NORMALIZED_EMAIL", "PURPOSE", "IS_CONSUMED", "EXPIRES_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Expires",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                column: "EXPIRES_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_Hash",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                column: "TOKEN_HASH",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PASSWORD_HISTORIES", schema: "IDENTITY");

            migrationBuilder.DropTable(name: "PASSWORD_RESET_TOKENS", schema: "IDENTITY");

            migrationBuilder.DropColumn(
                name: "ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropColumn(
                name: "PASSWORD_LAST_CHANGED",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropColumn(
                name: "CHECK_BREACHED_PASSWORDS",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "PASSWORD_HISTORY_COUNT",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "PASSWORD_REQUIRE_LOWERCASE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "ABSOLUTE_EXPIRES_AT",
                schema: "IDENTITY",
                table: "REFRESH_TOKENS"
            );

            migrationBuilder.DropColumn(
                name: "ACCOUNT_SETUP_TOKEN_FAILED_ATTEMPTS",
                schema: "IDENTITY",
                table: "ADMINS"
            );
        }
    }
}
