using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Idempotent Tier C RLS backfill from parent tables prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE integrations.webhook_delivery_logs c
                SET tenant_id = p.tenant_id
                FROM integrations.webhook_subscriptions p
                WHERE c.subscription_id = p.id
                  AND c.tenant_id IS NULL
                  AND p.tenant_id IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE integrations.api_key_usage_logs c
                SET tenant_id = p.tenant_id
                FROM integrations.api_keys p
                WHERE c.api_key_id = p.id
                  AND c.tenant_id = '00000000-0000-0000-0000-000000000000'::uuid;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE integrations.api_key_scope_change_logs c
                SET tenant_id = p.tenant_id
                FROM integrations.api_keys p
                WHERE c.api_key_id = p.id
                  AND c.tenant_id = '00000000-0000-0000-0000-000000000000'::uuid;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE integrations.api_key_daily_stats c
                SET tenant_id = p.tenant_id
                FROM integrations.api_keys p
                WHERE c.api_key_id = p.id
                  AND c.tenant_id = '00000000-0000-0000-0000-000000000000'::uuid;
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty tenant_id rows remain,
            // then drop temporary Guid.Empty column defaults so future inserts must supply tenant_id.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM integrations.api_key_usage_logs WHERE tenant_id = '00000000-0000-0000-0000-000000000000'::uuid) THEN
                        RAISE EXCEPTION 'Tier C RLS backfill left orphaned Guid.Empty tenant_id rows in integrations.api_key_usage_logs.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM integrations.api_key_scope_change_logs WHERE tenant_id = '00000000-0000-0000-0000-000000000000'::uuid) THEN
                        RAISE EXCEPTION 'Tier C RLS backfill left orphaned Guid.Empty tenant_id rows in integrations.api_key_scope_change_logs.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM integrations.api_key_daily_stats WHERE tenant_id = '00000000-0000-0000-0000-000000000000'::uuid) THEN
                        RAISE EXCEPTION 'Tier C RLS backfill left orphaned Guid.Empty tenant_id rows in integrations.api_key_daily_stats.';
                    END IF;
                END
                $$;

                ALTER TABLE integrations.api_key_usage_logs ALTER COLUMN tenant_id DROP DEFAULT;
                ALTER TABLE integrations.api_key_scope_change_logs ALTER COLUMN tenant_id DROP DEFAULT;
                ALTER TABLE integrations.api_key_daily_stats ALTER COLUMN tenant_id DROP DEFAULT;
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs");

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs");

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs");

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats");
        }
    }
}
