using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class SecurityIdentityRemediationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ALLOW_OWNER_BREAK_GLASS_LOCAL_LOGIN",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "AUTHENTICATION_MODE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "LAST_REVALIDATED_AT",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "REVALIDATION_FAILED_SINCE_UTC",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "REVALIDATION_FAILURE_COUNT",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "INITIATED_BY_ADMIN_ID",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TARGET_ADMIN_ID",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "REQUIRE_MFA_RE_ENROLLMENT",
                schema: "IDENTITY",
                table: "ADMINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS",
                columns: new[] { "TARGET_ADMIN_ID", "PURPOSE", "IS_CONSUMED", "EXPIRES_AT" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS"
            );

            migrationBuilder.DropColumn(
                name: "ALLOW_OWNER_BREAK_GLASS_LOCAL_LOGIN",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "AUTHENTICATION_MODE",
                schema: "IDENTITY",
                table: "TENANT_SETTINGS"
            );

            migrationBuilder.DropColumn(
                name: "LAST_REVALIDATED_AT",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.DropColumn(
                name: "REVALIDATION_FAILED_SINCE_UTC",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.DropColumn(
                name: "REVALIDATION_FAILURE_COUNT",
                schema: "IDENTITY",
                table: "TENANT_DOMAINS"
            );

            migrationBuilder.DropColumn(
                name: "INITIATED_BY_ADMIN_ID",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS"
            );

            migrationBuilder.DropColumn(
                name: "TARGET_ADMIN_ID",
                schema: "IDENTITY",
                table: "PASSWORD_RESET_TOKENS"
            );

            migrationBuilder.DropColumn(
                name: "REQUIRE_MFA_RE_ENROLLMENT",
                schema: "IDENTITY",
                table: "ADMINS"
            );
        }
    }
}
