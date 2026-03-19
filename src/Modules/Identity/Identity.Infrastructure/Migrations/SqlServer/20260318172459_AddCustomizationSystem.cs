using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCustomizationSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowAdminThemeOverride",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "AllowedAdminSettingsJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AllowedLayoutsJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomFeaturesJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 5000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DashboardThemeJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DraftBrandingJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSafeMode",
                table: "TenantSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LoginBrandingJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LoginTextOverridesJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyPolicyUrl",
                table: "TenantSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SettingsVersion",
                table: "TenantSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SlotConfigJson",
                table: "TenantSettings",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermsOfServiceUrl",
                table: "TenantSettings",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdminSettingsJson",
                table: "Admins",
                type: "nvarchar(max)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LoginThemes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PreviewImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThumbnailImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThemeDataJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: true),
                    ThemeSchemaVersion = table.Column<int>(type: "int", nullable: false),
                    IsFree = table.Column<bool>(type: "bit", nullable: false),
                    RequiredEdition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false),
                    UsageCount = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_LoginThemes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SettingsAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PreviousValueJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NewValueJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettingsAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SettingsAuditLogs_Admins_ChangedByAdminId",
                        column: x => x.ChangedByAdminId,
                        principalTable: "Admins",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SettingsAuditLogs_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefaultThemeJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: true),
                    LayoutCatalogJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: true),
                    SlotRegistryJson = table.Column<string>(type: "nvarchar(max)", maxLength: 20000, nullable: true),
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
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Category",
                table: "LoginThemes",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_IsActive",
                table: "LoginThemes",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_RequiredEdition",
                table: "LoginThemes",
                column: "RequiredEdition");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_Slug",
                table: "LoginThemes",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_ChangedByAdminId",
                table: "SettingsAuditLogs",
                column: "ChangedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId",
                table: "SettingsAuditLogs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId_ChangedAt",
                table: "SettingsAuditLogs",
                columns: new[] { "TenantId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SettingsAuditLogs_TenantId_VersionNumber",
                table: "SettingsAuditLogs",
                columns: new[] { "TenantId", "VersionNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoginThemes");

            migrationBuilder.DropTable(
                name: "SettingsAuditLogs");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "AllowAdminThemeOverride",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AllowedAdminSettingsJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AllowedLayoutsJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "CustomFeaturesJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DashboardThemeJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "DraftBrandingJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "IsSafeMode",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "LoginBrandingJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "LoginTextOverridesJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "PrivacyPolicyUrl",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "SettingsVersion",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "SlotConfigJson",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "TermsOfServiceUrl",
                table: "TenantSettings");

            migrationBuilder.DropColumn(
                name: "AdminSettingsJson",
                table: "Admins");
        }
    }
}
