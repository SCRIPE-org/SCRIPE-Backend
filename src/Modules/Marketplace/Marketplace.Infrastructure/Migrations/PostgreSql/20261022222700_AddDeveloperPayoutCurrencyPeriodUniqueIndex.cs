using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddDeveloperPayoutCurrencyPeriodUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_developer_payouts_developer_profile_id",
                schema: "marketplace",
                table: "developer_payouts"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "marketplace",
                table: "developer_payouts",
                columns: new[] { "developer_profile_id", "period_start", "period_end", "currency" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "marketplace",
                table: "developer_payouts"
            );

            migrationBuilder.CreateIndex(
                name: "IX_developer_payouts_developer_profile_id",
                schema: "marketplace",
                table: "developer_payouts",
                column: "developer_profile_id"
            );
        }
    }
}
