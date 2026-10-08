using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppCategories",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAMEEN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAMEAR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ICON = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCategories", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "DeveloperProfiles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPERNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    WEBSITE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SUPPORTEMAIL = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    BIO = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ISVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STRIPECONNECTACCOUNTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeveloperProfiles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "AppListings",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPERPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TAGLINE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    ICONURL = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    VERSION = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    ISPUBLISHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISFEATURED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    WITHDRAWALREASON = table.Column<string>(type: "CLOB", nullable: true),
                    AVERAGERATING = table.Column<decimal>(type: "DECIMAL(3,2)", precision: 3, scale: 2, nullable: false),
                    REVIEWCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTALINSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVEINSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppListings", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppListings_DeveloperProfiles_DEVELOPERPROFILEID",
                        column: x => x.DEVELOPERPROFILEID,
                        principalTable: "DeveloperProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeveloperPayouts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPERPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    PERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STRIPETRANSFERID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeveloperPayouts", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DeveloperPayouts_DeveloperProfiles_DEVELOPERPROFILEID",
                        column: x => x.DEVELOPERPROFILEID,
                        principalTable: "DeveloperProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppCategoryMappings",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPCATEGORYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCategoryMappings", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppCategoryMappings_AppCategories_APPCATEGORYID",
                        column: x => x.APPCATEGORYID,
                        principalTable: "AppCategories",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppCategoryMappings_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppInstallCounts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    NETINSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTALACTIVEINSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppInstallCounts", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppInstallCounts_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppPricings",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODEL = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    PRICE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    TRIALDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPricings", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppPricings_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppPurchases",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURCHASEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    AMOUNTPAID = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    STATUS = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchases", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppPurchases_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppReviews",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RATING = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CONTENT = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppReviews", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppReviews_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppScreenshots",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IMAGEURL = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    CAPTION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppScreenshots", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppScreenshots_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppSubmissions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLISTINGID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGINVERSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    SUBMITTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVIEWEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSubmissions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppSubmissions_AppListings_APPLISTINGID",
                        column: x => x.APPLISTINGID,
                        principalTable: "AppListings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppReviewReplies",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPREVIEWID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTENT = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppReviewReplies", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppReviewReplies_AppReviews_APPREVIEWID",
                        column: x => x.APPREVIEWID,
                        principalTable: "AppReviews",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppReviewTasks",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPSUBMISSIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNEDTOUSERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    FEEDBACK = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppReviewTasks", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AppReviewTasks_AppSubmissions_APPSUBMISSIONID",
                        column: x => x.APPSUBMISSIONID,
                        principalTable: "AppSubmissions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppCategories_SLUG",
                table: "AppCategories",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppCategoryMappings_APPCATEGORYID",
                table: "AppCategoryMappings",
                column: "APPCATEGORYID");

            migrationBuilder.CreateIndex(
                name: "IX_AppCategoryMappings_APPLISTINGID_APPCATEGORYID",
                table: "AppCategoryMappings",
                columns: new[] { "APPLISTINGID", "APPCATEGORYID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppInstallCounts_APPLISTINGID",
                table: "AppInstallCounts",
                column: "APPLISTINGID");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_DEVELOPERPROFILEID",
                table: "AppListings",
                column: "DEVELOPERPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_PLUGINID",
                table: "AppListings",
                column: "PLUGINID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPricings_APPLISTINGID",
                table: "AppPricings",
                column: "APPLISTINGID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchases_APPLISTINGID",
                table: "AppPurchases",
                column: "APPLISTINGID");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchases_TenantId_AppListingId",
                table: "AppPurchases",
                columns: new[] { "TENANTID", "APPLISTINGID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppReviewReplies_APPREVIEWID",
                table: "AppReviewReplies",
                column: "APPREVIEWID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppReviews_APPLISTINGID",
                table: "AppReviews",
                column: "APPLISTINGID");

            migrationBuilder.CreateIndex(
                name: "IX_AppReviewTasks_APPSUBMISSIONID",
                table: "AppReviewTasks",
                column: "APPSUBMISSIONID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppScreenshots_APPLISTINGID",
                table: "AppScreenshots",
                column: "APPLISTINGID");

            migrationBuilder.CreateIndex(
                name: "IX_AppSubmissions_APPLISTINGID",
                table: "AppSubmissions",
                column: "APPLISTINGID");

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperPayouts_DEVELOPERPROFILEID",
                table: "DeveloperPayouts",
                column: "DEVELOPERPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_DeveloperProfiles_TENANTID",
                table: "DeveloperProfiles",
                column: "TENANTID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppCategoryMappings");

            migrationBuilder.DropTable(
                name: "AppInstallCounts");

            migrationBuilder.DropTable(
                name: "AppPricings");

            migrationBuilder.DropTable(
                name: "AppPurchases");

            migrationBuilder.DropTable(
                name: "AppReviewReplies");

            migrationBuilder.DropTable(
                name: "AppReviewTasks");

            migrationBuilder.DropTable(
                name: "AppScreenshots");

            migrationBuilder.DropTable(
                name: "DeveloperPayouts");

            migrationBuilder.DropTable(
                name: "AppCategories");

            migrationBuilder.DropTable(
                name: "AppReviews");

            migrationBuilder.DropTable(
                name: "AppSubmissions");

            migrationBuilder.DropTable(
                name: "AppListings");

            migrationBuilder.DropTable(
                name: "DeveloperProfiles");
        }
    }
}
