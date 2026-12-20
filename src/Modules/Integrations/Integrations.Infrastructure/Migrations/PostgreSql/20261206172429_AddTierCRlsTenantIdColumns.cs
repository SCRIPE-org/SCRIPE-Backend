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
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_wh_dlv_logs_tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_usage_logs_tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_scope_chg_tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs"
            );

            migrationBuilder.DropIndex(
                name: "IX_ak_daily_stats_tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "webhook_delivery_logs"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_usage_logs"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_scope_change_logs"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "integrations",
                table: "api_key_daily_stats"
            );
        }
    }
}
