using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddRevenueAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsReportPreferences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cadence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    include_tenant_breakdown = table.Column<bool>(type: "boolean", nullable: false),
                    include_cohort_analysis = table.Column<bool>(type: "boolean", nullable: false),
                    include_health_scores = table.Column<bool>(type: "boolean", nullable: false),
                    include_forecasting = table.Column<bool>(type: "boolean", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    last_sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsReportPreferences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsSnapshots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    month = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    mrr_start = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_end = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_new = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_expansion = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_contraction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_churn = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    mrr_reactivation = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    active_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    new_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    churned_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_subscriptions = table.Column<int>(type: "integer", nullable: false),
                    trial_conversions = table.Column<int>(type: "integer", nullable: false),
                    total_revenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    arpu = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    admin_login_count = table.Column<int>(type: "integer", nullable: false),
                    user_login_count = table.Column<int>(type: "integer", nullable: false),
                    active_user_count = table.Column<int>(type: "integer", nullable: false),
                    total_user_count = table.Column<int>(type: "integer", nullable: false),
                    api_call_count = table.Column<int>(type: "integer", nullable: false),
                    health_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    previous_health_score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    at_risk_notified = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsSnapshots", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_admin_id",
                table: "AnalyticsReportPreferences",
                column: "admin_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_cadence",
                table: "AnalyticsReportPreferences",
                column: "cadence");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_is_deleted",
                table: "AnalyticsReportPreferences",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_health_score",
                table: "AnalyticsSnapshots",
                column: "health_score");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_is_deleted",
                table: "AnalyticsSnapshots",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_month",
                table: "AnalyticsSnapshots",
                column: "month");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_tenant_id",
                table: "AnalyticsSnapshots",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_tenant_id_month",
                table: "AnalyticsSnapshots",
                columns: new[] { "tenant_id", "month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsReportPreferences");

            migrationBuilder.DropTable(
                name: "AnalyticsSnapshots");
        }
    }
}
