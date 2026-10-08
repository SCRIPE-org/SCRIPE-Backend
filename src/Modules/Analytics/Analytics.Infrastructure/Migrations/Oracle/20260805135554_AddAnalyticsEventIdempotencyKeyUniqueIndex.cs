using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.Oracle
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
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "ANALYTICS_EVENTS");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "ANALYTICS_EVENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"IDEMPOTENCY_KEY\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "ANALYTICS_EVENTS");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "ANALYTICS_EVENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" });
        }
    }
}
