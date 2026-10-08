using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsEvents",
                table: "AnalyticsEvents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsDailyMetrics",
                table: "AnalyticsDailyMetrics");

            migrationBuilder.RenameTable(
                name: "AnalyticsEvents",
                newName: "analytics_events");

            migrationBuilder.RenameTable(
                name: "AnalyticsDailyMetrics",
                newName: "analytics_daily_metrics");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_tenant_id_idempotency_key",
                table: "analytics_events",
                newName: "IX_analytics_events_tenant_id_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_tenant_id_event_name_occurred_at",
                table: "analytics_events",
                newName: "IX_analytics_events_tenant_id_event_name_occurred_at");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_tenant_id",
                table: "analytics_events",
                newName: "IX_analytics_events_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_subject_entity_type_key_subject_entity_id",
                table: "analytics_events",
                newName: "IX_analytics_events_subject_entity_type_key_subject_entity_id");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsDailyMetrics_tenant_id_event_name_bucket_date_utc",
                table: "analytics_daily_metrics",
                newName: "IX_analytics_daily_metrics_tenant_id_event_name_bucket_date_utc");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsDailyMetrics_tenant_id",
                table: "analytics_daily_metrics",
                newName: "IX_analytics_daily_metrics_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_analytics_events",
                table: "analytics_events",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_analytics_daily_metrics",
                table: "analytics_daily_metrics",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_analytics_events",
                table: "analytics_events");

            migrationBuilder.DropPrimaryKey(
                name: "PK_analytics_daily_metrics",
                table: "analytics_daily_metrics");

            migrationBuilder.RenameTable(
                name: "analytics_events",
                newName: "AnalyticsEvents");

            migrationBuilder.RenameTable(
                name: "analytics_daily_metrics",
                newName: "AnalyticsDailyMetrics");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_events_tenant_id_idempotency_key",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_tenant_id_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_events_tenant_id_event_name_occurred_at",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_tenant_id_event_name_occurred_at");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_events_tenant_id",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_events_subject_entity_type_key_subject_entity_id",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_subject_entity_type_key_subject_entity_id");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_daily_metrics_tenant_id_event_name_bucket_date_utc",
                table: "AnalyticsDailyMetrics",
                newName: "IX_AnalyticsDailyMetrics_tenant_id_event_name_bucket_date_utc");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_daily_metrics_tenant_id",
                table: "AnalyticsDailyMetrics",
                newName: "IX_AnalyticsDailyMetrics_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsEvents",
                table: "AnalyticsEvents",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsDailyMetrics",
                table: "AnalyticsDailyMetrics",
                column: "id");
        }
    }
}
