using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddAnalyticsEventIdempotencyKeyUniqueIndex type.
    /// </summary>
    public partial class AddAnalyticsEventIdempotencyKeyUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_analytics_events_tenant_id_idempotency_key",
                table: "analytics_events");

            migrationBuilder.CreateIndex(
                name: "IX_analytics_events_tenant_id_idempotency_key",
                table: "analytics_events",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_analytics_events_tenant_id_idempotency_key",
                table: "analytics_events");

            migrationBuilder.CreateIndex(
                name: "IX_analytics_events_tenant_id_idempotency_key",
                table: "analytics_events",
                columns: new[] { "tenant_id", "idempotency_key" });
        }
    }
}
