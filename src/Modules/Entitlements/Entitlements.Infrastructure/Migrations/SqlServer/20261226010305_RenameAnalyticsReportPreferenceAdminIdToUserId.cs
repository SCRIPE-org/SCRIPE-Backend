using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameAnalyticsReportPreferenceAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AdminId",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                newName: "UserId"
            );

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_AdminId",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_UserId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_UserId",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_AdminId"
            );

            migrationBuilder.RenameColumn(
                name: "UserId",
                schema: "entitlements",
                table: "AnalyticsReportPreferences",
                newName: "AdminId"
            );
        }
    }
}
