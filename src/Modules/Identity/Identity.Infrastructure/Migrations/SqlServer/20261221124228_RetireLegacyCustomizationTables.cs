using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RetireLegacyCustomizationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DashboardPresets",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "LoginThemePurchases",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "TenantMenuOverrides",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "TenantThemeFavorites",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "ThemeApplyLogs",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "LoginThemes",
                schema: "identity");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DashboardPresets",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccentColor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreviewImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TagsJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThemeDataJson = table.Column<string>(type: "nvarchar(max)", maxLength: 50000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardPresets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DashboardPresets_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LoginThemes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccentColor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AuthorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CompatibleLayouts = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeprecatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeprecationNotice = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    FeaturedUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HasAccessibilityPreset = table.Column<bool>(type: "bit", nullable: false),
                    HasContentBlocks = table.Column<bool>(type: "bit", nullable: false),
                    HasDarkMode = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsAlsoBuyable = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false),
                    IsFree = table.Column<bool>(type: "bit", nullable: false),
                    IsNew = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    LikeCount = table.Column<int>(type: "int", nullable: false),
                    LongDescription = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    MinTierLevel = table.Column<int>(type: "int", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreviewDarkImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreviewImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PriceCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    PricingType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedBySlug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    ScreenshotsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TagsJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TargetIndustry = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ThemeDataJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: true),
                    ThemeSchemaVersion = table.Column<int>(type: "int", nullable: false),
                    ThumbnailImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UsageCount = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginThemes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantMenuOverrides",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MenuItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NameArOverride = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NameEnOverride = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OrderOverride = table.Column<int>(type: "int", nullable: true),
                    ParentMenuItemIdOverride = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    Scope = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantMenuOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantMenuOverrides_MenuItems_MenuItemId",
                        column: x => x.MenuItemId,
                        principalSchema: "identity",
                        principalTable: "MenuItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LoginThemePurchases",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsRefunded = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PurchasedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PurchasedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionRef = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginThemePurchases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoginThemePurchases_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantThemeFavorites",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FavoritedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantThemeFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ThemeApplyLogs",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    MergeMode = table.Column<bool>(type: "bit", nullable: false),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PreviousThemeSlug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ThemeSlug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WasPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThemeApplyLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Admins_AdminId",
                        column: x => x.AdminId,
                        principalSchema: "identity",
                        principalTable: "Admins",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalSchema: "identity",
                        principalTable: "LoginThemes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "identity",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_Category",
                schema: "identity",
                table: "DashboardPresets",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_IsDeleted",
                schema: "identity",
                table: "DashboardPresets",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_IsSystem",
                schema: "identity",
                table: "DashboardPresets",
                column: "IsSystem");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_Slug",
                schema: "identity",
                table: "DashboardPresets",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_TenantId",
                schema: "identity",
                table: "DashboardPresets",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPresets_TenantId_IsDeleted_IsActive",
                schema: "identity",
                table: "DashboardPresets",
                columns: new[] { "TenantId", "IsDeleted", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_LoginThemeId",
                schema: "identity",
                table: "LoginThemePurchases",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId",
                schema: "identity",
                table: "LoginThemePurchases",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId_LoginThemeId",
                schema: "identity",
                table: "LoginThemePurchases",
                columns: new[] { "TenantId", "LoginThemeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Category",
                schema: "identity",
                table: "LoginThemes",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive",
                schema: "identity",
                table: "LoginThemes",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_LikeCount",
                schema: "identity",
                table: "LoginThemes",
                columns: new[] { "IsActive", "LikeCount" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_UsageCount",
                schema: "identity",
                table: "LoginThemes",
                columns: new[] { "IsActive", "UsageCount" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsFeatured",
                schema: "identity",
                table: "LoginThemes",
                column: "IsFeatured");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsNew",
                schema: "identity",
                table: "LoginThemes",
                column: "IsNew");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_MinTierLevel",
                schema: "identity",
                table: "LoginThemes",
                column: "MinTierLevel");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_PricingType",
                schema: "identity",
                table: "LoginThemes",
                column: "PricingType");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Slug",
                schema: "identity",
                table: "LoginThemes",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_TargetIndustry",
                schema: "identity",
                table: "LoginThemes",
                column: "TargetIndustry");

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_AdminId",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_MenuItemId_TenantId_AdminId",
                schema: "identity",
                table: "TenantMenuOverrides",
                columns: new[] { "MenuItemId", "TenantId", "AdminId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [AdminId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_Scope",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "Scope");

            migrationBuilder.CreateIndex(
                name: "IX_TenantMenuOverrides_TenantId",
                schema: "identity",
                table: "TenantMenuOverrides",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId_LoginThemeId",
                schema: "identity",
                table: "TenantThemeFavorites",
                columns: new[] { "AdminId", "LoginThemeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_LoginThemeId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_TenantId",
                schema: "identity",
                table: "TenantThemeFavorites",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_AdminId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_LoginThemeId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId_AppliedAt",
                schema: "identity",
                table: "ThemeApplyLogs",
                columns: new[] { "TenantId", "AppliedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_ThemeSlug",
                schema: "identity",
                table: "ThemeApplyLogs",
                column: "ThemeSlug");
        }
    }
}
