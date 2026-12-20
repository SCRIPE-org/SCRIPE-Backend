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
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyUsageLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyDailyStats",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "WebhookDeliveryLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "ApiKeyUsageLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "ApiKeyDailyStats",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "WebhookDeliveryLogs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "ApiKeyUsageLogs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "ApiKeyDailyStats"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "WebhookDeliveryLogs"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyUsageLogs"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyScopeChangeLogs"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "integrations",
                table: "ApiKeyDailyStats"
            );
        }
    }
}
