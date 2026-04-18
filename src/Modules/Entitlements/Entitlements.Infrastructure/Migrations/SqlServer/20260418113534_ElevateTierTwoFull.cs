using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class ElevateTierTwoFull : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId_Key",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DisplayName",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "Key",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "ValueType",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "BillingCycle",
                table: "TenantPlans",
                newName: "Status");

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "UserSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ExternalPaymentId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GracePeriodEndsAt",
                table: "UserSubscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSelfService",
                table: "UserSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalPrice",
                table: "UserSubscriptions",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "UserSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromotionCode",
                table: "UserSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PromotionId",
                table: "UserSubscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SuspendedAt",
                table: "UserSubscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TenantPlanVersionNumber",
                table: "UserSubscriptions",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "TenantPlans",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowLifetime",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowMonthly",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowTrial",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowYearly",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BadgeText",
                table: "TenantPlans",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "TenantPlans",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentVersion",
                table: "TenantPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameAr",
                table: "TenantPlans",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameEn",
                table: "TenantPlans",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FallbackPlanId",
                table: "TenantPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GracePeriodDays",
                table: "TenantPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "IconName",
                table: "TenantPlans",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsContactSalesOnly",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsRetired",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSelfServiceEnabled",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaxSubscribers",
                table: "TenantPlans",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tagline",
                table: "TenantPlans",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TierLevel",
                table: "TenantPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TrialDiscountPercent",
                table: "TenantPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "TrialIsFree",
                table: "TenantPlans",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantFeatureDefinitionId",
                table: "TenantPlanFeatures",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "TenantFeatureDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DisplayNameEn = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DisplayNameAr = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ValueType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DefaultValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantFeatureDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    BillingCycle = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPrices_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPromotions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DiscountType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DiscountValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MaxRedemptions = table.Column<int>(type: "int", nullable: true),
                    CurrentRedemptions = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    MinimumAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    ApplicableCycles = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsAutoApplied = table.Column<bool>(type: "bit", nullable: false),
                    IsStackable = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanPromotions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanPromotions_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangeNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    FeatureValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PricingSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ArchivedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPlanVersions_TenantPlans_TenantPlanId",
                        column: x => x.TenantPlanId,
                        principalTable: "TenantPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_PromotionId",
                table: "UserSubscriptions",
                column: "PromotionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_FallbackPlanId",
                table: "TenantPlans",
                column: "FallbackPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_Status",
                table: "TenantPlans",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures",
                column: "TenantFeatureDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures",
                columns: new[] { "TenantPlanId", "TenantFeatureDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_IsDeleted",
                table: "TenantFeatureDefinitions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TenantId",
                table: "TenantFeatureDefinitions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TenantId_Key",
                table: "TenantFeatureDefinitions",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TenantPlanId",
                table: "TenantPlanPrices",
                column: "TenantPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TenantPlanId_Currency_BillingCycle",
                table: "TenantPlanPrices",
                columns: new[] { "TenantPlanId", "Currency", "BillingCycle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_IsDeleted",
                table: "TenantPlanPromotions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantId",
                table: "TenantPlanPromotions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantId_Code",
                table: "TenantPlanPromotions",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TenantPlanId",
                table: "TenantPlanPromotions",
                column: "TenantPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_IsDeleted",
                table: "TenantPlanVersions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_Status",
                table: "TenantPlanVersions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TenantPlanId",
                table: "TenantPlanVersions",
                column: "TenantPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TenantPlanId_VersionNumber",
                table: "TenantPlanVersions",
                columns: new[] { "TenantPlanId", "VersionNumber" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures",
                column: "TenantFeatureDefinitionId",
                principalTable: "TenantFeatureDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlans_TenantPlans_FallbackPlanId",
                table: "TenantPlans",
                column: "FallbackPlanId",
                principalTable: "TenantPlans",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PromotionId",
                table: "UserSubscriptions",
                column: "PromotionId",
                principalTable: "TenantPlanPromotions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlans_TenantPlans_FallbackPlanId",
                table: "TenantPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PromotionId",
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
                name: "IX_UserSubscriptions_PromotionId",
                table: "UserSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_FallbackPlanId",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlans_Status",
                table: "TenantPlans");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures");

            migrationBuilder.DropIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId_TenantFeatureDefinitionId",
                table: "TenantPlanFeatures");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "ExternalPaymentId",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "GracePeriodEndsAt",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "IsSelfService",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "OriginalPrice",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PromotionCode",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "PromotionId",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "TenantPlanVersionNumber",
                table: "UserSubscriptions");

            migrationBuilder.DropColumn(
                name: "AllowLifetime",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "AllowMonthly",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "AllowTrial",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "AllowYearly",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "BadgeText",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "CurrentVersion",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DisplayNameAr",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "DisplayNameEn",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "FallbackPlanId",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "GracePeriodDays",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "IconName",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "IsContactSalesOnly",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "IsRetired",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "IsSelfServiceEnabled",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "MaxSubscribers",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "Tagline",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TierLevel",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TrialDiscountPercent",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TrialIsFree",
                table: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "TenantFeatureDefinitionId",
                table: "TenantPlanFeatures");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "TenantPlans",
                newName: "BillingCycle");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "TenantPlans",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "TenantPlans",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "TenantPlans",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                table: "TenantPlanFeatures",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Key",
                table: "TenantPlanFeatures",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ValueType",
                table: "TenantPlanFeatures",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TenantPlanId_Key",
                table: "TenantPlanFeatures",
                columns: new[] { "TenantPlanId", "Key" },
                unique: true);
        }
    }
}
