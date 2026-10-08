using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddStripeEventLogOperationalIndex type.
    /// </summary>
    public partial class AddStripeEventLogOperationalIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_StripeEventLogs_status_processed_at",
                table: "StripeEventLogs",
                columns: new[] { "status", "processed_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StripeEventLogs_status_processed_at",
                table: "StripeEventLogs");
        }
    }
}
