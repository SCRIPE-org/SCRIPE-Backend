using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Idempotent Tier C RLS backfill from parent tables prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE "INTEGRATIONS"."WEBHOOK_DELIVERY_LOGS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "INTEGRATIONS"."WEBHOOK_SUBSCRIPTIONS" p
                    WHERE p."ID" = c."SUBSCRIPTION_ID"
                )
                WHERE c."TENANT_ID" IS NULL
                  AND EXISTS (
                      SELECT 1
                      FROM "INTEGRATIONS"."WEBHOOK_SUBSCRIPTIONS" p
                      WHERE p."ID" = c."SUBSCRIPTION_ID"
                        AND p."TENANT_ID" IS NOT NULL
                  )
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE "INTEGRATIONS"."API_KEY_USAGE_LOGS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "INTEGRATIONS"."API_KEYS" p
                    WHERE p."ID" = c."API_KEY_ID"
                )
                WHERE c."TENANT_ID" = HEXTORAW('00000000000000000000000000000000')
                  AND EXISTS (
                      SELECT 1
                      FROM "INTEGRATIONS"."API_KEYS" p
                      WHERE p."ID" = c."API_KEY_ID"
                  )
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE "INTEGRATIONS"."API_KEY_SCOPE_CHANGE_LOGS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "INTEGRATIONS"."API_KEYS" p
                    WHERE p."ID" = c."API_KEY_ID"
                )
                WHERE c."TENANT_ID" = HEXTORAW('00000000000000000000000000000000')
                  AND EXISTS (
                      SELECT 1
                      FROM "INTEGRATIONS"."API_KEYS" p
                      WHERE p."ID" = c."API_KEY_ID"
                  )
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE "INTEGRATIONS"."API_KEY_DAILY_STATS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "INTEGRATIONS"."API_KEYS" p
                    WHERE p."ID" = c."API_KEY_ID"
                )
                WHERE c."TENANT_ID" = HEXTORAW('00000000000000000000000000000000')
                  AND EXISTS (
                      SELECT 1
                      FROM "INTEGRATIONS"."API_KEYS" p
                      WHERE p."ID" = c."API_KEY_ID"
                  )
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty TENANT_ID rows remain,
            // then drop temporary Guid.Empty column defaults so future inserts must supply TENANT_ID.
            migrationBuilder.Sql(
                """
                DECLARE
                    v_orphans NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO v_orphans FROM "INTEGRATIONS"."API_KEY_USAGE_LOGS" WHERE "TENANT_ID" = HEXTORAW('00000000000000000000000000000000');
                    IF v_orphans > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Tier C RLS backfill left orphaned Guid.Empty TENANT_ID rows in INTEGRATIONS.API_KEY_USAGE_LOGS.');
                    END IF;

                    SELECT COUNT(*) INTO v_orphans FROM "INTEGRATIONS"."API_KEY_SCOPE_CHANGE_LOGS" WHERE "TENANT_ID" = HEXTORAW('00000000000000000000000000000000');
                    IF v_orphans > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Tier C RLS backfill left orphaned Guid.Empty TENANT_ID rows in INTEGRATIONS.API_KEY_SCOPE_CHANGE_LOGS.');
                    END IF;

                    SELECT COUNT(*) INTO v_orphans FROM "INTEGRATIONS"."API_KEY_DAILY_STATS" WHERE "TENANT_ID" = HEXTORAW('00000000000000000000000000000000');
                    IF v_orphans > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Tier C RLS backfill left orphaned Guid.Empty TENANT_ID rows in INTEGRATIONS.API_KEY_DAILY_STATS.');
                    END IF;
                END;
                """
            );

            migrationBuilder.Sql(
                """
                ALTER TABLE "INTEGRATIONS"."API_KEY_USAGE_LOGS" MODIFY ("TENANT_ID" DEFAULT NULL)
                """
            );

            migrationBuilder.Sql(
                """
                ALTER TABLE "INTEGRATIONS"."API_KEY_SCOPE_CHANGE_LOGS" MODIFY ("TENANT_ID" DEFAULT NULL)
                """
            );

            migrationBuilder.Sql(
                """
                ALTER TABLE "INTEGRATIONS"."API_KEY_DAILY_STATS" MODIFY ("TENANT_ID" DEFAULT NULL)
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS");

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS");

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS");

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS");
        }
    }
}
