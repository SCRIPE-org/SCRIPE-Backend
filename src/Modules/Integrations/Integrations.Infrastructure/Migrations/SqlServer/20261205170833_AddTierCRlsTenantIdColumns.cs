using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "WebhookDeliveryLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyUsageLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyDailyStats",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Idempotent Tier C RLS backfill from parent tables prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [integrations].[WebhookDeliveryLogs] c
                INNER JOIN [integrations].[WebhookSubscriptions] p ON c.[SubscriptionId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [integrations].[ApiKeyUsageLogs] c
                INNER JOIN [integrations].[ApiKeys] p ON c.[ApiKeyId] = p.[Id]
                WHERE c.[TenantId] = '00000000-0000-0000-0000-000000000000';
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [integrations].[ApiKeyScopeChangeLogs] c
                INNER JOIN [integrations].[ApiKeys] p ON c.[ApiKeyId] = p.[Id]
                WHERE c.[TenantId] = '00000000-0000-0000-0000-000000000000';
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [integrations].[ApiKeyDailyStats] c
                INNER JOIN [integrations].[ApiKeys] p ON c.[ApiKeyId] = p.[Id]
                WHERE c.[TenantId] = '00000000-0000-0000-0000-000000000000';
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty TenantId rows remain,
            // then drop temporary Guid.Empty column defaults so future inserts must supply TenantId.
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM [integrations].[ApiKeyUsageLogs] WHERE [TenantId] = '00000000-0000-0000-0000-000000000000')
                    THROW 50001, 'Tier C RLS backfill left orphaned Guid.Empty TenantId rows in [integrations].[ApiKeyUsageLogs].', 1;
                IF EXISTS (SELECT 1 FROM [integrations].[ApiKeyScopeChangeLogs] WHERE [TenantId] = '00000000-0000-0000-0000-000000000000')
                    THROW 50001, 'Tier C RLS backfill left orphaned Guid.Empty TenantId rows in [integrations].[ApiKeyScopeChangeLogs].', 1;
                IF EXISTS (SELECT 1 FROM [integrations].[ApiKeyDailyStats] WHERE [TenantId] = '00000000-0000-0000-0000-000000000000')
                    THROW 50001, 'Tier C RLS backfill left orphaned Guid.Empty TenantId rows in [integrations].[ApiKeyDailyStats].', 1;

                DECLARE @dropSql nvarchar(max) = N'';
                SELECT @dropSql = @dropSql + N'ALTER TABLE [integrations].' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
                FROM sys.default_constraints dc
                INNER JOIN sys.columns col ON col.object_id = dc.parent_object_id AND col.column_id = dc.parent_column_id
                INNER JOIN sys.tables t ON t.object_id = dc.parent_object_id
                INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                WHERE s.name = N'integrations'
                  AND t.name IN (N'ApiKeyUsageLogs', N'ApiKeyScopeChangeLogs', N'ApiKeyDailyStats')
                  AND col.name = N'TenantId';
                IF LEN(@dropSql) > 0
                    EXEC(@dropSql);
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "WebhookDeliveryLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "ApiKeyUsageLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "ApiKeyDailyStats",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "ApiKeyDailyStats");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyDailyStats");
        }
    }
}
