using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class MoveAnalyticsToSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "analytics");

            migrationBuilder.RenameTable(
                name: "analytics_events",
                newName: "analytics_events",
                newSchema: "analytics");

            migrationBuilder.RenameTable(
                name: "analytics_daily_metrics",
                newName: "analytics_daily_metrics",
                newSchema: "analytics");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "analytics_events",
                schema: "analytics",
                newName: "analytics_events");

            migrationBuilder.RenameTable(
                name: "analytics_daily_metrics",
                schema: "analytics",
                newName: "analytics_daily_metrics");
        }
    }
}
