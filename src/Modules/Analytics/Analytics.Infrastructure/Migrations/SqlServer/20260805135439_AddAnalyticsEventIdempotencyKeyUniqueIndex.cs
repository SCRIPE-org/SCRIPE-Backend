using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.SqlServer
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
                name: "IX_AnalyticsEvents_TenantId_IdempotencyKey",
                table: "AnalyticsEvents");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_TenantId_IdempotencyKey",
                table: "AnalyticsEvents",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [IdempotencyKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AnalyticsEvents_TenantId_IdempotencyKey",
                table: "AnalyticsEvents");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_TenantId_IdempotencyKey",
                table: "AnalyticsEvents",
                columns: new[] { "TenantId", "IdempotencyKey" });
        }
    }
}
