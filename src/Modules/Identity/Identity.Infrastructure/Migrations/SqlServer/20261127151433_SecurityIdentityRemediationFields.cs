using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class SecurityIdentityRemediationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowOwnerBreakGlassLocalLogin",
                schema: "identity",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<int>(
                name: "AuthenticationMode",
                schema: "identity",
                table: "TenantSettings",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "LastRevalidatedAt",
                schema: "identity",
                table: "TenantDomains",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "RevalidationFailedSinceUtc",
                schema: "identity",
                table: "TenantDomains",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RevalidationFailureCount",
                schema: "identity",
                table: "TenantDomains",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<Guid>(
                name: "InitiatedByAdminId",
                schema: "identity",
                table: "PasswordResetTokens",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TargetAdminId",
                schema: "identity",
                table: "PasswordResetTokens",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "RequireMfaReEnrollment",
                schema: "identity",
                table: "Admins",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "identity",
                table: "PasswordResetTokens",
                columns: new[] { "TargetAdminId", "Purpose", "IsConsumed", "ExpiresAt" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PwdResetTok_TargetAdmin",
                schema: "identity",
                table: "PasswordResetTokens"
            );

            migrationBuilder.DropColumn(
                name: "AllowOwnerBreakGlassLocalLogin",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(
                name: "AuthenticationMode",
                schema: "identity",
                table: "TenantSettings"
            );

            migrationBuilder.DropColumn(
                name: "LastRevalidatedAt",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.DropColumn(
                name: "RevalidationFailedSinceUtc",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.DropColumn(
                name: "RevalidationFailureCount",
                schema: "identity",
                table: "TenantDomains"
            );

            migrationBuilder.DropColumn(
                name: "InitiatedByAdminId",
                schema: "identity",
                table: "PasswordResetTokens"
            );

            migrationBuilder.DropColumn(
                name: "TargetAdminId",
                schema: "identity",
                table: "PasswordResetTokens"
            );

            migrationBuilder.DropColumn(
                name: "RequireMfaReEnrollment",
                schema: "identity",
                table: "Admins"
            );
        }
    }
}
