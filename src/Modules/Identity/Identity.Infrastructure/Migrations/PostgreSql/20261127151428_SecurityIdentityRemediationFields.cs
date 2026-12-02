using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SecurityIdentityRemediationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "allow_owner_break_glass_local_login",
                schema: "identity",
                table: "tenant_settings",
                type: "boolean",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "authentication_mode",
                schema: "identity",
                table: "tenant_settings",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "last_revalidated_at",
                schema: "identity",
                table: "tenant_domains",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "revalidation_failed_since_utc",
                schema: "identity",
                table: "tenant_domains",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "revalidation_failure_count",
                schema: "identity",
                table: "tenant_domains",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "initiated_by_admin_id",
                schema: "identity",
                table: "password_reset_tokens",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "target_admin_id",
                schema: "identity",
                table: "password_reset_tokens",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "require_mfa_re_enrollment",
                schema: "identity",
                table: "admins",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "identity",
                table: "password_reset_tokens",
                columns: new[] { "target_admin_id", "purpose", "is_consumed", "expires_at" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "identity",
                table: "password_reset_tokens"
            );

            migrationBuilder.DropColumn(
                name: "allow_owner_break_glass_local_login",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "authentication_mode",
                schema: "identity",
                table: "tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "last_revalidated_at",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.DropColumn(
                name: "revalidation_failed_since_utc",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.DropColumn(
                name: "revalidation_failure_count",
                schema: "identity",
                table: "tenant_domains"
            );

            migrationBuilder.DropColumn(
                name: "initiated_by_admin_id",
                schema: "identity",
                table: "password_reset_tokens"
            );

            migrationBuilder.DropColumn(
                name: "target_admin_id",
                schema: "identity",
                table: "password_reset_tokens"
            );

            migrationBuilder.DropColumn(
                name: "require_mfa_re_enrollment",
                schema: "identity",
                table: "admins"
            );
        }
    }
}
