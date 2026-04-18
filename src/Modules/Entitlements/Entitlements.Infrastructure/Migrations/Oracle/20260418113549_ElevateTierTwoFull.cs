using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class ElevateTierTwoFull : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_KEY",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "CURRENCY",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "PRICE",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAME",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "KEY",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "VALUETYPE",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "TenantPlans",
                newName: "STATUS");

            migrationBuilder.AddColumn<decimal>(
                name: "DISCOUNTAMOUNT",
                table: "UserSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EXTERNALPAYMENTID",
                table: "UserSubscriptions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GRACEPERIODENDSAT",
                table: "UserSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISSELFSERVICE",
                table: "UserSubscriptions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "ORIGINALPRICE",
                table: "UserSubscriptions",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PAYMENTMETHOD",
                table: "UserSubscriptions",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PROMOTIONCODE",
                table: "UserSubscriptions",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PROMOTIONID",
                table: "UserSubscriptions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SUSPENDEDAT",
                table: "UserSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TENANTPLANVERSIONNUMBER",
                table: "UserSubscriptions",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "DESCRIPTION",
                table: "TenantPlans",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWLIFETIME",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWMONTHLY",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWTRIAL",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWYEARLY",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BADGETEXT",
                table: "TenantPlans",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "COLOR",
                table: "TenantPlans",
                type: "VARCHAR2(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CURRENTVERSION",
                table: "TenantPlans",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEAR",
                table: "TenantPlans",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAMEEN",
                table: "TenantPlans",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FALLBACKPLANID",
                table: "TenantPlans",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GRACEPERIODDAYS",
                table: "TenantPlans",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ICONNAME",
                table: "TenantPlans",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISCONTACTSALESONLY",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISRETIRED",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ISSELFSERVICEENABLED",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MAXSUBSCRIBERS",
                table: "TenantPlans",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TAGLINE",
                table: "TenantPlans",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TIERLEVEL",
                table: "TenantPlans",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TRIALDISCOUNTPERCENT",
                table: "TenantPlans",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "TRIALISFREE",
                table: "TenantPlans",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "TenantFeatureDefinitions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    VALUETYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureDefinitions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPrices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    BILLINGCYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanPrices", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanPrices_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPromotions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISCOUNTTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DISCOUNTVALUE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MAXREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CURRENTREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MINIMUMAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    APPLICABLECYCLES = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISAUTOAPPLIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSTACKABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPromotions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanPromotions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGENOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    FEATUREVALUESJSON = table.Column<string>(type: "CLOB", nullable: false),
                    PRICINGSNAPSHOTJSON = table.Column<string>(type: "CLOB", nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    PUBLISHEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ARCHIVEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlanVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanVersions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_PROMOTIONID",
                table: "UserSubscriptions",
                column: "PROMOTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans",
                column: "FALLBACKPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_STATUS",
                table: "TenantPlans",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                column: "TENANTFEATUREDEFINITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                columns: new[] { "TENANTPLANID", "TENANTFEATUREDEFINITIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_ISDELETED",
                table: "TenantFeatureDefinitions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID",
                table: "TenantFeatureDefinitions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID_KEY",
                table: "TenantFeatureDefinitions",
                columns: new[] { "TENANTID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID",
                table: "TenantPlanPrices",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID_CURRENCY_BILLINGCYCLE",
                table: "TenantPlanPrices",
                columns: new[] { "TENANTPLANID", "CURRENCY", "BILLINGCYCLE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_ISDELETED",
                table: "TenantPlanPromotions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTID",
                table: "TenantPlanPromotions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTID_CODE",
                table: "TenantPlanPromotions",
                columns: new[] { "TENANTID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTPLANID",
                table: "TenantPlanPromotions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_ISDELETED",
                table: "TenantPlanVersions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_STATUS",
                table: "TenantPlanVersions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID",
                table: "TenantPlanVersions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID_VERSIONNUMBER",
                table: "TenantPlanVersions",
                columns: new[] { "TENANTPLANID", "VERSIONNUMBER" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                column: "TENANTFEATUREDEFINITIONID",
                principalTable: "TenantFeatureDefinitions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlans_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans",
                column: "FALLBACKPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PROMOTIONID",
                table: "UserSubscriptions",
                column: "PROMOTIONID",
                principalTable: "TenantPlanPromotions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlans_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PROMOTIONID",
                table: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "TenantPlanPrices");

            migrationBuilder.DropTable(
                name: "TenantPlanPromotions");

            migrationBuilder.DropTable(
                name: "TenantPlanVersions");

            migrationBuilder.DropIndex(
                name: "IX_UserSubscriptions_PROMOTIONID",
                table: "UserSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_STATUS",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "DISCOUNTAMOUNT",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "EXTERNALPAYMENTID",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "GRACEPERIODENDSAT",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "ISSELFSERVICE",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "ORIGINALPRICE",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PAYMENTMETHOD",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PROMOTIONCODE",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PROMOTIONID",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "SUSPENDEDAT",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "TENANTPLANVERSIONNUMBER",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "ALLOWLIFETIME",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ALLOWMONTHLY",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ALLOWTRIAL",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ALLOWYEARLY",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "BADGETEXT",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "COLOR",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "CURRENTVERSION",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEAR",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DISPLAYNAMEEN",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "FALLBACKPLANID",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "GRACEPERIODDAYS",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ICONNAME",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ISCONTACTSALESONLY",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ISRETIRED",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "ISSELFSERVICEENABLED",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "MAXSUBSCRIBERS",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TAGLINE",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TIERLEVEL",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TRIALDISCOUNTPERCENT",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TRIALISFREE",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "STATUS",
                table: "TenantPlans",
                newName: "BILLINGCYCLE");

            migrationBuilder.AlterColumn<string>(
                name: "DESCRIPTION",
                table: "TenantPlans",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CURRENCY",
                table: "TenantPlans",
                type: "VARCHAR2(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "PRICE",
                table: "TenantPlans",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYNAME",
                table: "TenantPlanFeatures",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KEY",
                table: "TenantPlanFeatures",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "VALUETYPE",
                table: "TenantPlanFeatures",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_KEY",
                table: "TenantPlanFeatures",
                columns: new[] { "TENANTPLANID", "KEY" },
                unique: true);
        }
    }
}
