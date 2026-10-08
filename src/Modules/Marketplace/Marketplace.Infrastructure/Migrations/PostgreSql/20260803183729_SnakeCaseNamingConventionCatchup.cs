using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppCategoryMappings_AppCategories_app_category_id",
                table: "AppCategoryMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppCategoryMappings_AppListings_app_listing_id",
                table: "AppCategoryMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppInstallCounts_AppListings_app_listing_id",
                table: "AppInstallCounts");

            migrationBuilder.DropForeignKey(
                name: "FK_AppListings_DeveloperProfiles_developer_profile_id",
                table: "AppListings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppPricings_AppListings_app_listing_id",
                table: "AppPricings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppPurchases_AppListings_app_listing_id",
                table: "AppPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviewReplies_AppReviews_app_review_id",
                table: "AppReviewReplies");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviews_AppListings_app_listing_id",
                table: "AppReviews");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviewTasks_AppSubmissions_app_submission_id",
                table: "AppReviewTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_AppScreenshots_AppListings_app_listing_id",
                table: "AppScreenshots");

            migrationBuilder.DropForeignKey(
                name: "FK_AppSubmissions_AppListings_app_listing_id",
                table: "AppSubmissions");

            migrationBuilder.DropForeignKey(
                name: "FK_DeveloperPayouts_DeveloperProfiles_developer_profile_id",
                table: "DeveloperPayouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeveloperProfiles",
                table: "DeveloperProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DeveloperPayouts",
                table: "DeveloperPayouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppSubmissions",
                table: "AppSubmissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppScreenshots",
                table: "AppScreenshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppReviewTasks",
                table: "AppReviewTasks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppReviews",
                table: "AppReviews");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppReviewReplies",
                table: "AppReviewReplies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppPurchases",
                table: "AppPurchases");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppPricings",
                table: "AppPricings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppListings",
                table: "AppListings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppInstallCounts",
                table: "AppInstallCounts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppCategoryMappings",
                table: "AppCategoryMappings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AppCategories",
                table: "AppCategories");

            migrationBuilder.RenameTable(
                name: "DeveloperProfiles",
                newName: "developer_profiles");

            migrationBuilder.RenameTable(
                name: "DeveloperPayouts",
                newName: "developer_payouts");

            migrationBuilder.RenameTable(
                name: "AppSubmissions",
                newName: "app_submissions");

            migrationBuilder.RenameTable(
                name: "AppScreenshots",
                newName: "app_screenshots");

            migrationBuilder.RenameTable(
                name: "AppReviewTasks",
                newName: "app_review_tasks");

            migrationBuilder.RenameTable(
                name: "AppReviews",
                newName: "app_reviews");

            migrationBuilder.RenameTable(
                name: "AppReviewReplies",
                newName: "app_review_replies");

            migrationBuilder.RenameTable(
                name: "AppPurchases",
                newName: "app_purchases");

            migrationBuilder.RenameTable(
                name: "AppPricings",
                newName: "app_pricings");

            migrationBuilder.RenameTable(
                name: "AppListings",
                newName: "app_listings");

            migrationBuilder.RenameTable(
                name: "AppInstallCounts",
                newName: "app_install_counts");

            migrationBuilder.RenameTable(
                name: "AppCategoryMappings",
                newName: "app_category_mappings");

            migrationBuilder.RenameTable(
                name: "AppCategories",
                newName: "app_categories");

            migrationBuilder.RenameIndex(
                name: "IX_DeveloperProfiles_tenant_id",
                table: "developer_profiles",
                newName: "IX_developer_profiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_DeveloperPayouts_developer_profile_id",
                table: "developer_payouts",
                newName: "IX_developer_payouts_developer_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppSubmissions_app_listing_id",
                table: "app_submissions",
                newName: "IX_app_submissions_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppScreenshots_app_listing_id",
                table: "app_screenshots",
                newName: "IX_app_screenshots_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviewTasks_app_submission_id",
                table: "app_review_tasks",
                newName: "IX_app_review_tasks_app_submission_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviews_app_listing_id",
                table: "app_reviews",
                newName: "IX_app_reviews_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviewReplies_app_review_id",
                table: "app_review_replies",
                newName: "IX_app_review_replies_app_review_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppPurchases_app_listing_id",
                table: "app_purchases",
                newName: "IX_app_purchases_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppPricings_app_listing_id",
                table: "app_pricings",
                newName: "IX_app_pricings_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppListings_plugin_id",
                table: "app_listings",
                newName: "IX_app_listings_plugin_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppListings_developer_profile_id",
                table: "app_listings",
                newName: "IX_app_listings_developer_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppInstallCounts_app_listing_id",
                table: "app_install_counts",
                newName: "IX_app_install_counts_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategoryMappings_app_listing_id_app_category_id",
                table: "app_category_mappings",
                newName: "IX_app_category_mappings_app_listing_id_app_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategoryMappings_app_category_id",
                table: "app_category_mappings",
                newName: "IX_app_category_mappings_app_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategories_slug",
                table: "app_categories",
                newName: "IX_app_categories_slug");

            migrationBuilder.AddPrimaryKey(
                name: "PK_developer_profiles",
                table: "developer_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_developer_payouts",
                table: "developer_payouts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_submissions",
                table: "app_submissions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_screenshots",
                table: "app_screenshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_review_tasks",
                table: "app_review_tasks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_reviews",
                table: "app_reviews",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_review_replies",
                table: "app_review_replies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_purchases",
                table: "app_purchases",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_pricings",
                table: "app_pricings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_listings",
                table: "app_listings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_install_counts",
                table: "app_install_counts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_category_mappings",
                table: "app_category_mappings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_app_categories",
                table: "app_categories",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_app_category_mappings_app_categories_app_category_id",
                table: "app_category_mappings",
                column: "app_category_id",
                principalTable: "app_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_category_mappings_app_listings_app_listing_id",
                table: "app_category_mappings",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_install_counts_app_listings_app_listing_id",
                table: "app_install_counts",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_listings_developer_profiles_developer_profile_id",
                table: "app_listings",
                column: "developer_profile_id",
                principalTable: "developer_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_app_pricings_app_listings_app_listing_id",
                table: "app_pricings",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_purchases_app_listings_app_listing_id",
                table: "app_purchases",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_app_review_replies_app_reviews_app_review_id",
                table: "app_review_replies",
                column: "app_review_id",
                principalTable: "app_reviews",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_review_tasks_app_submissions_app_submission_id",
                table: "app_review_tasks",
                column: "app_submission_id",
                principalTable: "app_submissions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_reviews_app_listings_app_listing_id",
                table: "app_reviews",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_screenshots_app_listings_app_listing_id",
                table: "app_screenshots",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_app_submissions_app_listings_app_listing_id",
                table: "app_submissions",
                column: "app_listing_id",
                principalTable: "app_listings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_developer_payouts_developer_profiles_developer_profile_id",
                table: "developer_payouts",
                column: "developer_profile_id",
                principalTable: "developer_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_app_category_mappings_app_categories_app_category_id",
                table: "app_category_mappings");

            migrationBuilder.DropForeignKey(
                name: "FK_app_category_mappings_app_listings_app_listing_id",
                table: "app_category_mappings");

            migrationBuilder.DropForeignKey(
                name: "FK_app_install_counts_app_listings_app_listing_id",
                table: "app_install_counts");

            migrationBuilder.DropForeignKey(
                name: "FK_app_listings_developer_profiles_developer_profile_id",
                table: "app_listings");

            migrationBuilder.DropForeignKey(
                name: "FK_app_pricings_app_listings_app_listing_id",
                table: "app_pricings");

            migrationBuilder.DropForeignKey(
                name: "FK_app_purchases_app_listings_app_listing_id",
                table: "app_purchases");

            migrationBuilder.DropForeignKey(
                name: "FK_app_review_replies_app_reviews_app_review_id",
                table: "app_review_replies");

            migrationBuilder.DropForeignKey(
                name: "FK_app_review_tasks_app_submissions_app_submission_id",
                table: "app_review_tasks");

            migrationBuilder.DropForeignKey(
                name: "FK_app_reviews_app_listings_app_listing_id",
                table: "app_reviews");

            migrationBuilder.DropForeignKey(
                name: "FK_app_screenshots_app_listings_app_listing_id",
                table: "app_screenshots");

            migrationBuilder.DropForeignKey(
                name: "FK_app_submissions_app_listings_app_listing_id",
                table: "app_submissions");

            migrationBuilder.DropForeignKey(
                name: "FK_developer_payouts_developer_profiles_developer_profile_id",
                table: "developer_payouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_developer_profiles",
                table: "developer_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_developer_payouts",
                table: "developer_payouts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_submissions",
                table: "app_submissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_screenshots",
                table: "app_screenshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_reviews",
                table: "app_reviews");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_review_tasks",
                table: "app_review_tasks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_review_replies",
                table: "app_review_replies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_purchases",
                table: "app_purchases");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_pricings",
                table: "app_pricings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_listings",
                table: "app_listings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_install_counts",
                table: "app_install_counts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_category_mappings",
                table: "app_category_mappings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_app_categories",
                table: "app_categories");

            migrationBuilder.RenameTable(
                name: "developer_profiles",
                newName: "DeveloperProfiles");

            migrationBuilder.RenameTable(
                name: "developer_payouts",
                newName: "DeveloperPayouts");

            migrationBuilder.RenameTable(
                name: "app_submissions",
                newName: "AppSubmissions");

            migrationBuilder.RenameTable(
                name: "app_screenshots",
                newName: "AppScreenshots");

            migrationBuilder.RenameTable(
                name: "app_reviews",
                newName: "AppReviews");

            migrationBuilder.RenameTable(
                name: "app_review_tasks",
                newName: "AppReviewTasks");

            migrationBuilder.RenameTable(
                name: "app_review_replies",
                newName: "AppReviewReplies");

            migrationBuilder.RenameTable(
                name: "app_purchases",
                newName: "AppPurchases");

            migrationBuilder.RenameTable(
                name: "app_pricings",
                newName: "AppPricings");

            migrationBuilder.RenameTable(
                name: "app_listings",
                newName: "AppListings");

            migrationBuilder.RenameTable(
                name: "app_install_counts",
                newName: "AppInstallCounts");

            migrationBuilder.RenameTable(
                name: "app_category_mappings",
                newName: "AppCategoryMappings");

            migrationBuilder.RenameTable(
                name: "app_categories",
                newName: "AppCategories");

            migrationBuilder.RenameIndex(
                name: "IX_developer_profiles_tenant_id",
                table: "DeveloperProfiles",
                newName: "IX_DeveloperProfiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_developer_payouts_developer_profile_id",
                table: "DeveloperPayouts",
                newName: "IX_DeveloperPayouts_developer_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_submissions_app_listing_id",
                table: "AppSubmissions",
                newName: "IX_AppSubmissions_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_screenshots_app_listing_id",
                table: "AppScreenshots",
                newName: "IX_AppScreenshots_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_reviews_app_listing_id",
                table: "AppReviews",
                newName: "IX_AppReviews_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_review_tasks_app_submission_id",
                table: "AppReviewTasks",
                newName: "IX_AppReviewTasks_app_submission_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_review_replies_app_review_id",
                table: "AppReviewReplies",
                newName: "IX_AppReviewReplies_app_review_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_purchases_app_listing_id",
                table: "AppPurchases",
                newName: "IX_AppPurchases_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_pricings_app_listing_id",
                table: "AppPricings",
                newName: "IX_AppPricings_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_listings_plugin_id",
                table: "AppListings",
                newName: "IX_AppListings_plugin_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_listings_developer_profile_id",
                table: "AppListings",
                newName: "IX_AppListings_developer_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_install_counts_app_listing_id",
                table: "AppInstallCounts",
                newName: "IX_AppInstallCounts_app_listing_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_category_mappings_app_listing_id_app_category_id",
                table: "AppCategoryMappings",
                newName: "IX_AppCategoryMappings_app_listing_id_app_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_category_mappings_app_category_id",
                table: "AppCategoryMappings",
                newName: "IX_AppCategoryMappings_app_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_app_categories_slug",
                table: "AppCategories",
                newName: "IX_AppCategories_slug");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeveloperProfiles",
                table: "DeveloperProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeveloperPayouts",
                table: "DeveloperPayouts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppSubmissions",
                table: "AppSubmissions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppScreenshots",
                table: "AppScreenshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviews",
                table: "AppReviews",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviewTasks",
                table: "AppReviewTasks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviewReplies",
                table: "AppReviewReplies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppPurchases",
                table: "AppPurchases",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppPricings",
                table: "AppPricings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppListings",
                table: "AppListings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppInstallCounts",
                table: "AppInstallCounts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppCategoryMappings",
                table: "AppCategoryMappings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppCategories",
                table: "AppCategories",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_AppCategoryMappings_AppCategories_app_category_id",
                table: "AppCategoryMappings",
                column: "app_category_id",
                principalTable: "AppCategories",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppCategoryMappings_AppListings_app_listing_id",
                table: "AppCategoryMappings",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppInstallCounts_AppListings_app_listing_id",
                table: "AppInstallCounts",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppListings_DeveloperProfiles_developer_profile_id",
                table: "AppListings",
                column: "developer_profile_id",
                principalTable: "DeveloperProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppPricings_AppListings_app_listing_id",
                table: "AppPricings",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppPurchases_AppListings_app_listing_id",
                table: "AppPurchases",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviewReplies_AppReviews_app_review_id",
                table: "AppReviewReplies",
                column: "app_review_id",
                principalTable: "AppReviews",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviews_AppListings_app_listing_id",
                table: "AppReviews",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviewTasks_AppSubmissions_app_submission_id",
                table: "AppReviewTasks",
                column: "app_submission_id",
                principalTable: "AppSubmissions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppScreenshots_AppListings_app_listing_id",
                table: "AppScreenshots",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSubmissions_AppListings_app_listing_id",
                table: "AppSubmissions",
                column: "app_listing_id",
                principalTable: "AppListings",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DeveloperPayouts_DeveloperProfiles_developer_profile_id",
                table: "DeveloperPayouts",
                column: "developer_profile_id",
                principalTable: "DeveloperProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
