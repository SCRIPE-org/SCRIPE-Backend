using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.Oracle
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
                name: "FK_AppCategoryMappings_AppCategories_APPCATEGORYID",
                table: "AppCategoryMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppCategoryMappings_AppListings_APPLISTINGID",
                table: "AppCategoryMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppInstallCounts_AppListings_APPLISTINGID",
                table: "AppInstallCounts");

            migrationBuilder.DropForeignKey(
                name: "FK_AppListings_DeveloperProfiles_DEVELOPERPROFILEID",
                table: "AppListings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppPricings_AppListings_APPLISTINGID",
                table: "AppPricings");

            migrationBuilder.DropForeignKey(
                name: "FK_AppPurchases_AppListings_APPLISTINGID",
                table: "AppPurchases");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviewReplies_AppReviews_APPREVIEWID",
                table: "AppReviewReplies");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviews_AppListings_APPLISTINGID",
                table: "AppReviews");

            migrationBuilder.DropForeignKey(
                name: "FK_AppReviewTasks_AppSubmissions_APPSUBMISSIONID",
                table: "AppReviewTasks");

            migrationBuilder.DropForeignKey(
                name: "FK_AppScreenshots_AppListings_APPLISTINGID",
                table: "AppScreenshots");

            migrationBuilder.DropForeignKey(
                name: "FK_AppSubmissions_AppListings_APPLISTINGID",
                table: "AppSubmissions");

            migrationBuilder.DropForeignKey(
                name: "FK_DeveloperPayouts_DeveloperProfiles_DEVELOPERPROFILEID",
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
                newName: "DEVELOPER_PROFILES");

            migrationBuilder.RenameTable(
                name: "DeveloperPayouts",
                newName: "DEVELOPER_PAYOUTS");

            migrationBuilder.RenameTable(
                name: "AppSubmissions",
                newName: "APP_SUBMISSIONS");

            migrationBuilder.RenameTable(
                name: "AppScreenshots",
                newName: "APP_SCREENSHOTS");

            migrationBuilder.RenameTable(
                name: "AppReviewTasks",
                newName: "APP_REVIEW_TASKS");

            migrationBuilder.RenameTable(
                name: "AppReviews",
                newName: "APP_REVIEWS");

            migrationBuilder.RenameTable(
                name: "AppReviewReplies",
                newName: "APP_REVIEW_REPLIES");

            migrationBuilder.RenameTable(
                name: "AppPurchases",
                newName: "APP_PURCHASES");

            migrationBuilder.RenameTable(
                name: "AppPricings",
                newName: "APP_PRICINGS");

            migrationBuilder.RenameTable(
                name: "AppListings",
                newName: "APP_LISTINGS");

            migrationBuilder.RenameTable(
                name: "AppInstallCounts",
                newName: "APP_INSTALL_COUNTS");

            migrationBuilder.RenameTable(
                name: "AppCategoryMappings",
                newName: "APP_CATEGORY_MAPPINGS");

            migrationBuilder.RenameTable(
                name: "AppCategories",
                newName: "APP_CATEGORIES");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DEVELOPER_PROFILES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUPPORTEMAIL",
                table: "DEVELOPER_PROFILES",
                newName: "SUPPORT_EMAIL");

            migrationBuilder.RenameColumn(
                name: "STRIPECONNECTACCOUNTID",
                table: "DEVELOPER_PROFILES",
                newName: "STRIPE_CONNECT_ACCOUNT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DEVELOPER_PROFILES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DEVELOPER_PROFILES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISVERIFIED",
                table: "DEVELOPER_PROFILES",
                newName: "IS_VERIFIED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DEVELOPER_PROFILES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DEVELOPER_PROFILES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPERNAME",
                table: "DEVELOPER_PROFILES",
                newName: "DEVELOPER_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DEVELOPER_PROFILES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DEVELOPER_PROFILES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DEVELOPER_PROFILES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DEVELOPER_PROFILES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_DeveloperProfiles_TENANTID",
                table: "DEVELOPER_PROFILES",
                newName: "IX_DEVELOPER_PROFILES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPETRANSFERID",
                table: "DEVELOPER_PAYOUTS",
                newName: "STRIPE_TRANSFER_ID");

            migrationBuilder.RenameColumn(
                name: "PERIODSTART",
                table: "DEVELOPER_PAYOUTS",
                newName: "PERIOD_START");

            migrationBuilder.RenameColumn(
                name: "PERIODEND",
                table: "DEVELOPER_PAYOUTS",
                newName: "PERIOD_END");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DEVELOPER_PAYOUTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DEVELOPER_PAYOUTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DEVELOPER_PAYOUTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DEVELOPER_PAYOUTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPERPROFILEID",
                table: "DEVELOPER_PAYOUTS",
                newName: "DEVELOPER_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DEVELOPER_PAYOUTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DEVELOPER_PAYOUTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DEVELOPER_PAYOUTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DEVELOPER_PAYOUTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_DeveloperPayouts_DEVELOPERPROFILEID",
                table: "DEVELOPER_PAYOUTS",
                newName: "IX_DEVELOPER_PAYOUTS_DEVELOPER_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "SUBMITTEDAT",
                table: "APP_SUBMISSIONS",
                newName: "SUBMITTED_AT");

            migrationBuilder.RenameColumn(
                name: "REVIEWEDAT",
                table: "APP_SUBMISSIONS",
                newName: "REVIEWED_AT");

            migrationBuilder.RenameColumn(
                name: "PLUGINVERSIONID",
                table: "APP_SUBMISSIONS",
                newName: "PLUGIN_VERSION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_SUBMISSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_SUBMISSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_SUBMISSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_SUBMISSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_SUBMISSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_SUBMISSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_SUBMISSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_SUBMISSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_SUBMISSIONS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppSubmissions_APPLISTINGID",
                table: "APP_SUBMISSIONS",
                newName: "IX_APP_SUBMISSIONS_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "APP_SCREENSHOTS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_SCREENSHOTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_SCREENSHOTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_SCREENSHOTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_SCREENSHOTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IMAGEURL",
                table: "APP_SCREENSHOTS",
                newName: "IMAGE_URL");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_SCREENSHOTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_SCREENSHOTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_SCREENSHOTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_SCREENSHOTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_SCREENSHOTS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppScreenshots_APPLISTINGID",
                table: "APP_SCREENSHOTS",
                newName: "IX_APP_SCREENSHOTS_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_REVIEW_TASKS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_REVIEW_TASKS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_REVIEW_TASKS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_REVIEW_TASKS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_REVIEW_TASKS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_REVIEW_TASKS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_REVIEW_TASKS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_REVIEW_TASKS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDTOUSERID",
                table: "APP_REVIEW_TASKS",
                newName: "ASSIGNED_TO_USER_ID");

            migrationBuilder.RenameColumn(
                name: "APPSUBMISSIONID",
                table: "APP_REVIEW_TASKS",
                newName: "APP_SUBMISSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviewTasks_APPSUBMISSIONID",
                table: "APP_REVIEW_TASKS",
                newName: "IX_APP_REVIEW_TASKS_APP_SUBMISSION_ID");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "APP_REVIEWS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "APP_REVIEWS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_REVIEWS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_REVIEWS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_REVIEWS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_REVIEWS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_REVIEWS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_REVIEWS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_REVIEWS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_REVIEWS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_REVIEWS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviews_APPLISTINGID",
                table: "APP_REVIEWS",
                newName: "IX_APP_REVIEWS_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_REVIEW_REPLIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_REVIEW_REPLIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_REVIEW_REPLIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_REVIEW_REPLIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_REVIEW_REPLIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_REVIEW_REPLIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_REVIEW_REPLIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_REVIEW_REPLIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPREVIEWID",
                table: "APP_REVIEW_REPLIES",
                newName: "APP_REVIEW_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppReviewReplies_APPREVIEWID",
                table: "APP_REVIEW_REPLIES",
                newName: "IX_APP_REVIEW_REPLIES_APP_REVIEW_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "APP_PURCHASES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PURCHASEDATE",
                table: "APP_PURCHASES",
                newName: "PURCHASE_DATE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_PURCHASES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_PURCHASES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_PURCHASES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_PURCHASES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_PURCHASES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_PURCHASES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_PURCHASES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_PURCHASES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_PURCHASES",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "AMOUNTPAID",
                table: "APP_PURCHASES",
                newName: "AMOUNT_PAID");

            migrationBuilder.RenameIndex(
                name: "IX_AppPurchases_APPLISTINGID",
                table: "APP_PURCHASES",
                newName: "IX_APP_PURCHASES_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "TRIALDAYS",
                table: "APP_PRICINGS",
                newName: "TRIAL_DAYS");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_PRICINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_PRICINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_PRICINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_PRICINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_PRICINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_PRICINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_PRICINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_PRICINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_PRICINGS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppPricings_APPLISTINGID",
                table: "APP_PRICINGS",
                newName: "IX_APP_PRICINGS_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "WITHDRAWALREASON",
                table: "APP_LISTINGS",
                newName: "WITHDRAWAL_REASON");

            migrationBuilder.RenameColumn(
                name: "TOTALINSTALLS",
                table: "APP_LISTINGS",
                newName: "TOTAL_INSTALLS");

            migrationBuilder.RenameColumn(
                name: "REVIEWCOUNT",
                table: "APP_LISTINGS",
                newName: "REVIEW_COUNT");

            migrationBuilder.RenameColumn(
                name: "PLUGINID",
                table: "APP_LISTINGS",
                newName: "PLUGIN_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_LISTINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_LISTINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISPUBLISHED",
                table: "APP_LISTINGS",
                newName: "IS_PUBLISHED");

            migrationBuilder.RenameColumn(
                name: "ISFEATURED",
                table: "APP_LISTINGS",
                newName: "IS_FEATURED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_LISTINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_LISTINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONURL",
                table: "APP_LISTINGS",
                newName: "ICON_URL");

            migrationBuilder.RenameColumn(
                name: "DEVELOPERPROFILEID",
                table: "APP_LISTINGS",
                newName: "DEVELOPER_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_LISTINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_LISTINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_LISTINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_LISTINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "AVERAGERATING",
                table: "APP_LISTINGS",
                newName: "AVERAGE_RATING");

            migrationBuilder.RenameColumn(
                name: "ACTIVEINSTALLS",
                table: "APP_LISTINGS",
                newName: "ACTIVE_INSTALLS");

            migrationBuilder.RenameIndex(
                name: "IX_AppListings_PLUGINID",
                table: "APP_LISTINGS",
                newName: "IX_APP_LISTINGS_PLUGIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppListings_DEVELOPERPROFILEID",
                table: "APP_LISTINGS",
                newName: "IX_APP_LISTINGS_DEVELOPER_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "TOTALACTIVEINSTALLS",
                table: "APP_INSTALL_COUNTS",
                newName: "TOTAL_ACTIVE_INSTALLS");

            migrationBuilder.RenameColumn(
                name: "NETINSTALLS",
                table: "APP_INSTALL_COUNTS",
                newName: "NET_INSTALLS");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_INSTALL_COUNTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_INSTALL_COUNTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_INSTALL_COUNTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_INSTALL_COUNTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_INSTALL_COUNTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_INSTALL_COUNTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_INSTALL_COUNTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_INSTALL_COUNTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_INSTALL_COUNTS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppInstallCounts_APPLISTINGID",
                table: "APP_INSTALL_COUNTS",
                newName: "IX_APP_INSTALL_COUNTS_APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLISTINGID",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "APP_LISTING_ID");

            migrationBuilder.RenameColumn(
                name: "APPCATEGORYID",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "APP_CATEGORY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategoryMappings_APPLISTINGID_APPCATEGORYID",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "IX_APP_CATEGORY_MAPPINGS_APP_LISTING_ID_APP_CATEGORY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategoryMappings_APPCATEGORYID",
                table: "APP_CATEGORY_MAPPINGS",
                newName: "IX_APP_CATEGORY_MAPPINGS_APP_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "APP_CATEGORIES",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "NAMEEN",
                table: "APP_CATEGORIES",
                newName: "NAME_EN");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "APP_CATEGORIES",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "APP_CATEGORIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "APP_CATEGORIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "APP_CATEGORIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "APP_CATEGORIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "APP_CATEGORIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "APP_CATEGORIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "APP_CATEGORIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "APP_CATEGORIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_AppCategories_SLUG",
                table: "APP_CATEGORIES",
                newName: "IX_APP_CATEGORIES_SLUG");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DEVELOPER_PROFILES",
                table: "DEVELOPER_PROFILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DEVELOPER_PAYOUTS",
                table: "DEVELOPER_PAYOUTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_SUBMISSIONS",
                table: "APP_SUBMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_SCREENSHOTS",
                table: "APP_SCREENSHOTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_REVIEW_TASKS",
                table: "APP_REVIEW_TASKS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_REVIEWS",
                table: "APP_REVIEWS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_REVIEW_REPLIES",
                table: "APP_REVIEW_REPLIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_PURCHASES",
                table: "APP_PURCHASES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_PRICINGS",
                table: "APP_PRICINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_LISTINGS",
                table: "APP_LISTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_INSTALL_COUNTS",
                table: "APP_INSTALL_COUNTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_CATEGORY_MAPPINGS",
                table: "APP_CATEGORY_MAPPINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_APP_CATEGORIES",
                table: "APP_CATEGORIES",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_APP_CATEGORY_MAPPINGS_APP_CATEGORIES_APP_CATEGORY_ID",
                table: "APP_CATEGORY_MAPPINGS",
                column: "APP_CATEGORY_ID",
                principalTable: "APP_CATEGORIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_CATEGORY_MAPPINGS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_CATEGORY_MAPPINGS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_INSTALL_COUNTS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_INSTALL_COUNTS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_LISTINGS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                table: "APP_LISTINGS",
                column: "DEVELOPER_PROFILE_ID",
                principalTable: "DEVELOPER_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_PRICINGS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_PRICINGS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_PURCHASES_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_PURCHASES",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_REVIEW_REPLIES_APP_REVIEWS_APP_REVIEW_ID",
                table: "APP_REVIEW_REPLIES",
                column: "APP_REVIEW_ID",
                principalTable: "APP_REVIEWS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_REVIEW_TASKS_APP_SUBMISSIONS_APP_SUBMISSION_ID",
                table: "APP_REVIEW_TASKS",
                column: "APP_SUBMISSION_ID",
                principalTable: "APP_SUBMISSIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_REVIEWS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_REVIEWS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_SCREENSHOTS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_SCREENSHOTS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_APP_SUBMISSIONS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_SUBMISSIONS",
                column: "APP_LISTING_ID",
                principalTable: "APP_LISTINGS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DEVELOPER_PAYOUTS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                table: "DEVELOPER_PAYOUTS",
                column: "DEVELOPER_PROFILE_ID",
                principalTable: "DEVELOPER_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_APP_CATEGORY_MAPPINGS_APP_CATEGORIES_APP_CATEGORY_ID",
                table: "APP_CATEGORY_MAPPINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_CATEGORY_MAPPINGS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_CATEGORY_MAPPINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_INSTALL_COUNTS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_INSTALL_COUNTS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_LISTINGS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                table: "APP_LISTINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_PRICINGS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_PRICINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_PURCHASES_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_PURCHASES");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_REVIEW_REPLIES_APP_REVIEWS_APP_REVIEW_ID",
                table: "APP_REVIEW_REPLIES");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_REVIEW_TASKS_APP_SUBMISSIONS_APP_SUBMISSION_ID",
                table: "APP_REVIEW_TASKS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_REVIEWS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_REVIEWS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_SCREENSHOTS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_SCREENSHOTS");

            migrationBuilder.DropForeignKey(
                name: "FK_APP_SUBMISSIONS_APP_LISTINGS_APP_LISTING_ID",
                table: "APP_SUBMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEVELOPER_PAYOUTS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                table: "DEVELOPER_PAYOUTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DEVELOPER_PROFILES",
                table: "DEVELOPER_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DEVELOPER_PAYOUTS",
                table: "DEVELOPER_PAYOUTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_SUBMISSIONS",
                table: "APP_SUBMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_SCREENSHOTS",
                table: "APP_SCREENSHOTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_REVIEWS",
                table: "APP_REVIEWS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_REVIEW_TASKS",
                table: "APP_REVIEW_TASKS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_REVIEW_REPLIES",
                table: "APP_REVIEW_REPLIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_PURCHASES",
                table: "APP_PURCHASES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_PRICINGS",
                table: "APP_PRICINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_LISTINGS",
                table: "APP_LISTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_INSTALL_COUNTS",
                table: "APP_INSTALL_COUNTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_CATEGORY_MAPPINGS",
                table: "APP_CATEGORY_MAPPINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_APP_CATEGORIES",
                table: "APP_CATEGORIES");

            migrationBuilder.RenameTable(
                name: "DEVELOPER_PROFILES",
                newName: "DeveloperProfiles");

            migrationBuilder.RenameTable(
                name: "DEVELOPER_PAYOUTS",
                newName: "DeveloperPayouts");

            migrationBuilder.RenameTable(
                name: "APP_SUBMISSIONS",
                newName: "AppSubmissions");

            migrationBuilder.RenameTable(
                name: "APP_SCREENSHOTS",
                newName: "AppScreenshots");

            migrationBuilder.RenameTable(
                name: "APP_REVIEWS",
                newName: "AppReviews");

            migrationBuilder.RenameTable(
                name: "APP_REVIEW_TASKS",
                newName: "AppReviewTasks");

            migrationBuilder.RenameTable(
                name: "APP_REVIEW_REPLIES",
                newName: "AppReviewReplies");

            migrationBuilder.RenameTable(
                name: "APP_PURCHASES",
                newName: "AppPurchases");

            migrationBuilder.RenameTable(
                name: "APP_PRICINGS",
                newName: "AppPricings");

            migrationBuilder.RenameTable(
                name: "APP_LISTINGS",
                newName: "AppListings");

            migrationBuilder.RenameTable(
                name: "APP_INSTALL_COUNTS",
                newName: "AppInstallCounts");

            migrationBuilder.RenameTable(
                name: "APP_CATEGORY_MAPPINGS",
                newName: "AppCategoryMappings");

            migrationBuilder.RenameTable(
                name: "APP_CATEGORIES",
                newName: "AppCategories");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "DeveloperProfiles",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUPPORT_EMAIL",
                table: "DeveloperProfiles",
                newName: "SUPPORTEMAIL");

            migrationBuilder.RenameColumn(
                name: "STRIPE_CONNECT_ACCOUNT_ID",
                table: "DeveloperProfiles",
                newName: "STRIPECONNECTACCOUNTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DeveloperProfiles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DeveloperProfiles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_VERIFIED",
                table: "DeveloperProfiles",
                newName: "ISVERIFIED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DeveloperProfiles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DeveloperProfiles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPER_NAME",
                table: "DeveloperProfiles",
                newName: "DEVELOPERNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DeveloperProfiles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DeveloperProfiles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DeveloperProfiles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DeveloperProfiles",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_DEVELOPER_PROFILES_TENANT_ID",
                table: "DeveloperProfiles",
                newName: "IX_DeveloperProfiles_TENANTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_TRANSFER_ID",
                table: "DeveloperPayouts",
                newName: "STRIPETRANSFERID");

            migrationBuilder.RenameColumn(
                name: "PERIOD_START",
                table: "DeveloperPayouts",
                newName: "PERIODSTART");

            migrationBuilder.RenameColumn(
                name: "PERIOD_END",
                table: "DeveloperPayouts",
                newName: "PERIODEND");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DeveloperPayouts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DeveloperPayouts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DeveloperPayouts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DeveloperPayouts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEVELOPER_PROFILE_ID",
                table: "DeveloperPayouts",
                newName: "DEVELOPERPROFILEID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DeveloperPayouts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DeveloperPayouts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DeveloperPayouts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DeveloperPayouts",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_DEVELOPER_PAYOUTS_DEVELOPER_PROFILE_ID",
                table: "DeveloperPayouts",
                newName: "IX_DeveloperPayouts_DEVELOPERPROFILEID");

            migrationBuilder.RenameColumn(
                name: "SUBMITTED_AT",
                table: "AppSubmissions",
                newName: "SUBMITTEDAT");

            migrationBuilder.RenameColumn(
                name: "REVIEWED_AT",
                table: "AppSubmissions",
                newName: "REVIEWEDAT");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_VERSION_ID",
                table: "AppSubmissions",
                newName: "PLUGINVERSIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppSubmissions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppSubmissions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppSubmissions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppSubmissions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppSubmissions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppSubmissions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppSubmissions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppSubmissions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppSubmissions",
                newName: "APPLISTINGID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_SUBMISSIONS_APP_LISTING_ID",
                table: "AppSubmissions",
                newName: "IX_AppSubmissions_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "AppScreenshots",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppScreenshots",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppScreenshots",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppScreenshots",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppScreenshots",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IMAGE_URL",
                table: "AppScreenshots",
                newName: "IMAGEURL");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppScreenshots",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppScreenshots",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppScreenshots",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppScreenshots",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppScreenshots",
                newName: "APPLISTINGID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_SCREENSHOTS_APP_LISTING_ID",
                table: "AppScreenshots",
                newName: "IX_AppScreenshots_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "AppReviews",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AppReviews",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppReviews",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppReviews",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppReviews",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppReviews",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppReviews",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppReviews",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppReviews",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppReviews",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppReviews",
                newName: "APPLISTINGID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_REVIEWS_APP_LISTING_ID",
                table: "AppReviews",
                newName: "IX_AppReviews_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppReviewTasks",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppReviewTasks",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppReviewTasks",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppReviewTasks",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppReviewTasks",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppReviewTasks",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppReviewTasks",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppReviewTasks",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_USER_ID",
                table: "AppReviewTasks",
                newName: "ASSIGNEDTOUSERID");

            migrationBuilder.RenameColumn(
                name: "APP_SUBMISSION_ID",
                table: "AppReviewTasks",
                newName: "APPSUBMISSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_REVIEW_TASKS_APP_SUBMISSION_ID",
                table: "AppReviewTasks",
                newName: "IX_AppReviewTasks_APPSUBMISSIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppReviewReplies",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppReviewReplies",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppReviewReplies",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppReviewReplies",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppReviewReplies",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppReviewReplies",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppReviewReplies",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppReviewReplies",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_REVIEW_ID",
                table: "AppReviewReplies",
                newName: "APPREVIEWID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_REVIEW_REPLIES_APP_REVIEW_ID",
                table: "AppReviewReplies",
                newName: "IX_AppReviewReplies_APPREVIEWID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AppPurchases",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PURCHASE_DATE",
                table: "AppPurchases",
                newName: "PURCHASEDATE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppPurchases",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppPurchases",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppPurchases",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppPurchases",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppPurchases",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppPurchases",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppPurchases",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppPurchases",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppPurchases",
                newName: "APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "AMOUNT_PAID",
                table: "AppPurchases",
                newName: "AMOUNTPAID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_PURCHASES_APP_LISTING_ID",
                table: "AppPurchases",
                newName: "IX_AppPurchases_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "TRIAL_DAYS",
                table: "AppPricings",
                newName: "TRIALDAYS");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppPricings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppPricings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppPricings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppPricings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppPricings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppPricings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppPricings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppPricings",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppPricings",
                newName: "APPLISTINGID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_PRICINGS_APP_LISTING_ID",
                table: "AppPricings",
                newName: "IX_AppPricings_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "WITHDRAWAL_REASON",
                table: "AppListings",
                newName: "WITHDRAWALREASON");

            migrationBuilder.RenameColumn(
                name: "TOTAL_INSTALLS",
                table: "AppListings",
                newName: "TOTALINSTALLS");

            migrationBuilder.RenameColumn(
                name: "REVIEW_COUNT",
                table: "AppListings",
                newName: "REVIEWCOUNT");

            migrationBuilder.RenameColumn(
                name: "PLUGIN_ID",
                table: "AppListings",
                newName: "PLUGINID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppListings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppListings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_PUBLISHED",
                table: "AppListings",
                newName: "ISPUBLISHED");

            migrationBuilder.RenameColumn(
                name: "IS_FEATURED",
                table: "AppListings",
                newName: "ISFEATURED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppListings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppListings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_URL",
                table: "AppListings",
                newName: "ICONURL");

            migrationBuilder.RenameColumn(
                name: "DEVELOPER_PROFILE_ID",
                table: "AppListings",
                newName: "DEVELOPERPROFILEID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppListings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppListings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppListings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppListings",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "AVERAGE_RATING",
                table: "AppListings",
                newName: "AVERAGERATING");

            migrationBuilder.RenameColumn(
                name: "ACTIVE_INSTALLS",
                table: "AppListings",
                newName: "ACTIVEINSTALLS");

            migrationBuilder.RenameIndex(
                name: "IX_APP_LISTINGS_PLUGIN_ID",
                table: "AppListings",
                newName: "IX_AppListings_PLUGINID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_LISTINGS_DEVELOPER_PROFILE_ID",
                table: "AppListings",
                newName: "IX_AppListings_DEVELOPERPROFILEID");

            migrationBuilder.RenameColumn(
                name: "TOTAL_ACTIVE_INSTALLS",
                table: "AppInstallCounts",
                newName: "TOTALACTIVEINSTALLS");

            migrationBuilder.RenameColumn(
                name: "NET_INSTALLS",
                table: "AppInstallCounts",
                newName: "NETINSTALLS");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppInstallCounts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppInstallCounts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppInstallCounts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppInstallCounts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppInstallCounts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppInstallCounts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppInstallCounts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppInstallCounts",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppInstallCounts",
                newName: "APPLISTINGID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_INSTALL_COUNTS_APP_LISTING_ID",
                table: "AppInstallCounts",
                newName: "IX_AppInstallCounts_APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppCategoryMappings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppCategoryMappings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppCategoryMappings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppCategoryMappings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppCategoryMappings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppCategoryMappings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppCategoryMappings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppCategoryMappings",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APP_LISTING_ID",
                table: "AppCategoryMappings",
                newName: "APPLISTINGID");

            migrationBuilder.RenameColumn(
                name: "APP_CATEGORY_ID",
                table: "AppCategoryMappings",
                newName: "APPCATEGORYID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_CATEGORY_MAPPINGS_APP_LISTING_ID_APP_CATEGORY_ID",
                table: "AppCategoryMappings",
                newName: "IX_AppCategoryMappings_APPLISTINGID_APPCATEGORYID");

            migrationBuilder.RenameIndex(
                name: "IX_APP_CATEGORY_MAPPINGS_APP_CATEGORY_ID",
                table: "AppCategoryMappings",
                newName: "IX_AppCategoryMappings_APPCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "AppCategories",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "NAME_EN",
                table: "AppCategories",
                newName: "NAMEEN");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "AppCategories",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AppCategories",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AppCategories",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AppCategories",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AppCategories",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AppCategories",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AppCategories",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AppCategories",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AppCategories",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_APP_CATEGORIES_SLUG",
                table: "AppCategories",
                newName: "IX_AppCategories_SLUG");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeveloperProfiles",
                table: "DeveloperProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DeveloperPayouts",
                table: "DeveloperPayouts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppSubmissions",
                table: "AppSubmissions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppScreenshots",
                table: "AppScreenshots",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviews",
                table: "AppReviews",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviewTasks",
                table: "AppReviewTasks",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppReviewReplies",
                table: "AppReviewReplies",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppPurchases",
                table: "AppPurchases",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppPricings",
                table: "AppPricings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppListings",
                table: "AppListings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppInstallCounts",
                table: "AppInstallCounts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppCategoryMappings",
                table: "AppCategoryMappings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AppCategories",
                table: "AppCategories",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_AppCategoryMappings_AppCategories_APPCATEGORYID",
                table: "AppCategoryMappings",
                column: "APPCATEGORYID",
                principalTable: "AppCategories",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppCategoryMappings_AppListings_APPLISTINGID",
                table: "AppCategoryMappings",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppInstallCounts_AppListings_APPLISTINGID",
                table: "AppInstallCounts",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppListings_DeveloperProfiles_DEVELOPERPROFILEID",
                table: "AppListings",
                column: "DEVELOPERPROFILEID",
                principalTable: "DeveloperProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppPricings_AppListings_APPLISTINGID",
                table: "AppPricings",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppPurchases_AppListings_APPLISTINGID",
                table: "AppPurchases",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviewReplies_AppReviews_APPREVIEWID",
                table: "AppReviewReplies",
                column: "APPREVIEWID",
                principalTable: "AppReviews",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviews_AppListings_APPLISTINGID",
                table: "AppReviews",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppReviewTasks_AppSubmissions_APPSUBMISSIONID",
                table: "AppReviewTasks",
                column: "APPSUBMISSIONID",
                principalTable: "AppSubmissions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppScreenshots_AppListings_APPLISTINGID",
                table: "AppScreenshots",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AppSubmissions_AppListings_APPLISTINGID",
                table: "AppSubmissions",
                column: "APPLISTINGID",
                principalTable: "AppListings",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DeveloperPayouts_DeveloperProfiles_DEVELOPERPROFILEID",
                table: "DeveloperPayouts",
                column: "DEVELOPERPROFILEID",
                principalTable: "DeveloperProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
