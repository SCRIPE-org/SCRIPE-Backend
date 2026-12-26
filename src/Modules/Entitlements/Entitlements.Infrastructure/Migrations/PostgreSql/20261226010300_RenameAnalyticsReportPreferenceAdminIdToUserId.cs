using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameAnalyticsReportPreferenceAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "admin_id",
                schema: "entitlements",
                table: "analytics_report_preferences",
                newName: "user_id"
            );

            migrationBuilder.RenameIndex(
                name: "IX_analytics_report_preferences_admin_id",
                schema: "entitlements",
                table: "analytics_report_preferences",
                newName: "IX_analytics_report_preferences_user_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_analytics_report_preferences_user_id",
                schema: "entitlements",
                table: "analytics_report_preferences",
                newName: "IX_analytics_report_preferences_admin_id"
            );

            migrationBuilder.RenameColumn(
                name: "user_id",
                schema: "entitlements",
                table: "analytics_report_preferences",
                newName: "admin_id"
            );
        }
    }
}
