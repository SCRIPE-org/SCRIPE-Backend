using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddDeveloperPayoutCurrencyPeriodUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeveloperPayouts_DeveloperProfileId",
                schema: "marketplace",
                table: "DeveloperPayouts"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "marketplace",
                table: "DeveloperPayouts",
                columns: new[] { "DeveloperProfileId", "PeriodStart", "PeriodEnd", "Currency" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeveloperPayouts_Profile_Period_Currency",
                schema: "marketplace",
                table: "DeveloperPayouts"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperPayouts_DeveloperProfileId",
                schema: "marketplace",
                table: "DeveloperPayouts",
                column: "DeveloperProfileId"
            );
        }
    }
}
