using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameAnalyticsReportPreferenceAdminIdToUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "USER_ID"
            );

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_ADMIN_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IX_ANALYTICS_REPORT_PREFERENCES_USER_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_USER_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IX_ANALYTICS_REPORT_PREFERENCES_ADMIN_ID"
            );

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                schema: "ENTITLEMENTS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "ADMIN_ID"
            );
        }
    }
}
