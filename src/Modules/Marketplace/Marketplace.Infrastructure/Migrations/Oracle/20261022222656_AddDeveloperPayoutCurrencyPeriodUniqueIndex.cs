using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddDeveloperPayoutCurrencyPeriodUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DEVELOPER_PAYOUTS_DEVELOPER_PROFILE_ID",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PAYOUTS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PAYOUTS",
                columns: new[] { "DEVELOPER_PROFILE_ID", "PERIOD_START", "PERIOD_END", "CURRENCY" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PAYOUTS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVELOPER_PAYOUTS_DEVELOPER_PROFILE_ID",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PAYOUTS",
                column: "DEVELOPER_PROFILE_ID"
            );
        }
    }
}
