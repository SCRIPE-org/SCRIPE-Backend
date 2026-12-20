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
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_DELIVERY_LOGS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_USAGE_LOGS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_SCOPE_CHANGE_LOGS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "INTEGRATIONS",
                table: "API_KEY_DAILY_STATS"
            );
        }
    }
}
