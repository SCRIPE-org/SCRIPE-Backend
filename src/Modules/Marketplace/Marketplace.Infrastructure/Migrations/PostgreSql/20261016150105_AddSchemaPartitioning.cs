using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "marketplace");

            migrationBuilder.RenameTable(
                name: "marketplace_commission_settings",
                newName: "marketplace_commission_settings",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "developer_profiles",
                newName: "developer_profiles",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "developer_payouts",
                newName: "developer_payouts",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_submissions",
                newName: "app_submissions",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_screenshots",
                newName: "app_screenshots",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_reviews",
                newName: "app_reviews",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_review_tasks",
                newName: "app_review_tasks",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_review_replies",
                newName: "app_review_replies",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_purchases",
                newName: "app_purchases",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_pricings",
                newName: "app_pricings",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_listings",
                newName: "app_listings",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_install_counts",
                newName: "app_install_counts",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_category_mappings",
                newName: "app_category_mappings",
                newSchema: "marketplace");

            migrationBuilder.RenameTable(
                name: "app_categories",
                newName: "app_categories",
                newSchema: "marketplace");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "marketplace_commission_settings",
                schema: "marketplace",
                newName: "marketplace_commission_settings");

            migrationBuilder.RenameTable(
                name: "developer_profiles",
                schema: "marketplace",
                newName: "developer_profiles");

            migrationBuilder.RenameTable(
                name: "developer_payouts",
                schema: "marketplace",
                newName: "developer_payouts");

            migrationBuilder.RenameTable(
                name: "app_submissions",
                schema: "marketplace",
                newName: "app_submissions");

            migrationBuilder.RenameTable(
                name: "app_screenshots",
                schema: "marketplace",
                newName: "app_screenshots");

            migrationBuilder.RenameTable(
                name: "app_reviews",
                schema: "marketplace",
                newName: "app_reviews");

            migrationBuilder.RenameTable(
                name: "app_review_tasks",
                schema: "marketplace",
                newName: "app_review_tasks");

            migrationBuilder.RenameTable(
                name: "app_review_replies",
                schema: "marketplace",
                newName: "app_review_replies");

            migrationBuilder.RenameTable(
                name: "app_purchases",
                schema: "marketplace",
                newName: "app_purchases");

            migrationBuilder.RenameTable(
                name: "app_pricings",
                schema: "marketplace",
                newName: "app_pricings");

            migrationBuilder.RenameTable(
                name: "app_listings",
                schema: "marketplace",
                newName: "app_listings");

            migrationBuilder.RenameTable(
                name: "app_install_counts",
                schema: "marketplace",
                newName: "app_install_counts");

            migrationBuilder.RenameTable(
                name: "app_category_mappings",
                schema: "marketplace",
                newName: "app_category_mappings");

            migrationBuilder.RenameTable(
                name: "app_categories",
                schema: "marketplace",
                newName: "app_categories");
        }
    }
}
