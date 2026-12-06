using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeviceRegistrations_DeviceIdentifier",
                schema: "identity",
                table: "DeviceRegistrations");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "identity",
                table: "ScopeGrants",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "identity",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "identity",
                table: "OtpCodes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "identity",
                table: "DeviceRegistrations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "identity",
                table: "AdminPasskeys",
                type: "uniqueidentifier",
                nullable: true);

            // Idempotent Tier C RLS backfill from parent Admins/Users prior to unique & B-tree index creation.
            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[ScopeGrants] c
                INNER JOIN [identity].[Admins] p ON c.[AdminId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[AdminPasskeys] c
                INNER JOIN [identity].[Admins] p ON c.[AdminId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[RefreshTokens] c
                INNER JOIN [identity].[Admins] p ON c.[AdminId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[RefreshTokens] c
                INNER JOIN [identity].[Users] p ON c.[UserId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[OtpCodes] c
                INNER JOIN [identity].[Admins] p ON c.[AdminId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[OtpCodes] c
                INNER JOIN [identity].[Users] p ON c.[UserId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[DeviceRegistrations] c
                INNER JOIN [identity].[Admins] p ON c.[AdminId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [identity].[DeviceRegistrations] c
                INNER JOIN [identity].[Users] p ON c.[UserId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "identity",
                table: "ScopeGrants",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "identity",
                table: "RefreshTokens",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "identity",
                table: "OtpCodes",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_platform_device",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "DeviceIdentifier",
                unique: true,
                filter: "[TenantId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "identity",
                table: "DeviceRegistrations",
                columns: new[] { "TenantId", "DeviceIdentifier" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "identity",
                table: "AdminPasskeys",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_scope_grants_tenant_id",
                schema: "identity",
                table: "ScopeGrants");

            migrationBuilder.DropIndex(
                name: "IX_refresh_tokens_tenant_id",
                schema: "identity",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_otp_codes_tenant_id",
                schema: "identity",
                table: "OtpCodes");

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_platform_device",
                schema: "identity",
                table: "DeviceRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_device",
                schema: "identity",
                table: "DeviceRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_dev_regs_tenant_id",
                schema: "identity",
                table: "DeviceRegistrations");

            migrationBuilder.DropIndex(
                name: "IX_admin_passkeys_tenant_id",
                schema: "identity",
                table: "AdminPasskeys");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "identity",
                table: "ScopeGrants");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "identity",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "identity",
                table: "OtpCodes");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "identity",
                table: "DeviceRegistrations");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "identity",
                table: "AdminPasskeys");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceRegistrations_DeviceIdentifier",
                schema: "identity",
                table: "DeviceRegistrations",
                column: "DeviceIdentifier",
                unique: true);
        }
    }
}
