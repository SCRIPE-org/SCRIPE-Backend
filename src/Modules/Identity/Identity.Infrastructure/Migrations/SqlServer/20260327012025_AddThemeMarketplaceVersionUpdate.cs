using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddThemeMarketplaceVersionUpdate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthPagesBrandingJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 15000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DraftAuthPagesBrandingJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 15000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccentColor",
                table: "LoginThemes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AuthorName",
                table: "LoginThemes",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompatibleLayouts",
                table: "LoginThemes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeprecatedAt",
                table: "LoginThemes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeprecationNotice",
                table: "LoginThemes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FeaturedUntil",
                table: "LoginThemes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasAccessibilityPreset",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasContentBlocks",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasDarkMode",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFeatured",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsNew",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LikeCount",
                table: "LoginThemes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LongDescription",
                table: "LoginThemes",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreviewDarkImageUrl",
                table: "LoginThemes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAt",
                table: "LoginThemes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReplacedBySlug",
                table: "LoginThemes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScreenshotsJson",
                table: "LoginThemes",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagsJson",
                table: "LoginThemes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetIndustry",
                table: "LoginThemes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Version",
                table: "LoginThemes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantThemeFavorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FavoritedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantThemeFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Admins_AdminId",
                        column: x => x.AdminId,
                        principalTable: "Admins",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TenantThemeFavorites_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ThemeApplyLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ThemeSlug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PreviousThemeSlug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WasPublished = table.Column<bool>(type: "bit", nullable: false),
                    MergeMode = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThemeApplyLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Admins_AdminId",
                        column: x => x.AdminId,
                        principalTable: "Admins",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalTable: "LoginThemes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ThemeApplyLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_LikeCount",
                table: "LoginThemes",
                columns: new[] { "IsActive", "LikeCount" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive_UsageCount",
                table: "LoginThemes",
                columns: new[] { "IsActive", "UsageCount" });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsFeatured",
                table: "LoginThemes",
                column: "IsFeatured");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsNew",
                table: "LoginThemes",
                column: "IsNew");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_TargetIndustry",
                table: "LoginThemes",
                column: "TargetIndustry");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId",
                table: "TenantThemeFavorites",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_AdminId_LoginThemeId",
                table: "TenantThemeFavorites",
                columns: new[] { "AdminId", "LoginThemeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_LoginThemeId",
                table: "TenantThemeFavorites",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantThemeFavorites_TenantId",
                table: "TenantThemeFavorites",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_AdminId",
                table: "ThemeApplyLogs",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_LoginThemeId",
                table: "ThemeApplyLogs",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId",
                table: "ThemeApplyLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_TenantId_AppliedAt",
                table: "ThemeApplyLogs",
                columns: new[] { "TenantId", "AppliedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ThemeApplyLogs_ThemeSlug",
                table: "ThemeApplyLogs",
                column: "ThemeSlug");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantThemeFavorites");

            migrationBuilder.DropTable(
                name: "ThemeApplyLogs");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_IsActive_LikeCount",
                table: "LoginThemes");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_IsActive_UsageCount",
                table: "LoginThemes");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_IsFeatured",
                table: "LoginThemes");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_IsNew",
                table: "LoginThemes");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_TargetIndustry",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "AuthPagesBrandingJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DraftAuthPagesBrandingJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AccentColor",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "AuthorName",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "CompatibleLayouts",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "DeprecatedAt",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "DeprecationNotice",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "FeaturedUntil",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "HasAccessibilityPreset",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "HasContentBlocks",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "HasDarkMode",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "IsFeatured",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "IsNew",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "LikeCount",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "LongDescription",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "PreviewDarkImageUrl",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "ReplacedBySlug",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "ScreenshotsJson",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "TagsJson",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "TargetIndustry",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "LoginThemes");
        }
    }
}
