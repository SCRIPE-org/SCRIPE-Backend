using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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
                name: "IX_StripeEventLogs_STATUS_PROCESSEDAT",
                table: "StripeEventLogs",
                columns: new[] { "STATUS", "PROCESSEDAT" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StripeEventLogs_STATUS_PROCESSEDAT",
                table: "StripeEventLogs");
        }
    }
}
