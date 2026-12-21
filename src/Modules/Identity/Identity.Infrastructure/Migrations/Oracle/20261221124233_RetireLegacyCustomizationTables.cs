using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RetireLegacyCustomizationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DASHBOARD_PRESETS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "LOGIN_THEME_PURCHASES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_MENU_OVERRIDES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "TENANT_THEME_FAVORITES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "THEME_APPLY_LOGS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "LOGIN_THEMES",
                schema: "IDENTITY");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DASHBOARD_PRESETS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCENT_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIEW_IMAGE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TAGS_JSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    THEME_DATA_JSON = table.Column<string>(type: "CLOB", maxLength: 50000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DASHBOARD_PRESETS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DASHBOARD_PRESETS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LOGIN_THEMES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACCENT_COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    AUTHOR_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    COMPATIBLE_LAYOUTS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPRECATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEPRECATION_NOTICE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FEATURED_UNTIL = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    HAS_ACCESSIBILITY_PRESET = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HAS_CONTENT_BLOCKS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    HAS_DARK_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ALSO_BUYABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_FEATURED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_FREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_NEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LIKE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LONG_DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    MIN_TIER_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIEW_DARK_IMAGE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIEW_IMAGE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PRICE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    PRICE_CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: true),
                    PRICING_TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    PUBLISHED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REPLACED_BY_SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    SCREENSHOTS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TAGS_JSON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TARGET_INDUSTRY = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    THEME_DATA_JSON = table.Column<string>(type: "CLOB", maxLength: 20000, nullable: true),
                    THEME_SCHEMA_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    THUMBNAIL_IMAGE_URL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    USAGE_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VERSION = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOGIN_THEMES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TENANT_MENU_OVERRIDES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MENU_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_HIDDEN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_AR_OVERRIDE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NAME_EN_OVERRIDE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ORDER_OVERRIDE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PARENT_MENU_ITEM_ID_OVERRIDE = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    SCOPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_MENU_OVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_MENU_OVERRIDES_MENU_ITEMS_MENU_ITEM_ID",
                        column: x => x.MENU_ITEM_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "MENU_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LOGIN_THEME_PURCHASES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_REFUNDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PAID_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    PURCHASED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PURCHASED_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REFUNDED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TRANSACTION_REF = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOGIN_THEME_PURCHASES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LOGIN_THEME_PURCHASES_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TENANT_THEME_FAVORITES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FAVORITED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANT_THEME_FAVORITES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TENANT_THEME_FAVORITES_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "THEME_APPLY_LOGS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGIN_THEME_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MERGE_MODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    PREVIOUS_THEME_SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    THEME_SLUG = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    WAS_PUBLISHED = table.Column<bool>(type: "NUMBER(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_THEME_APPLY_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_ADMINS_ADMIN_ID",
                        column: x => x.ADMIN_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "ADMINS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_LOGIN_THEMES_LOGIN_THEME_ID",
                        column: x => x.LOGIN_THEME_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "LOGIN_THEMES",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_THEME_APPLY_LOGS_TENANTS_TENANT_ID",
                        column: x => x.TENANT_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_CATEGORY",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_IS_DELETED",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_IS_SYSTEM",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "IS_SYSTEM");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_SLUG",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DASHBOARD_PRESETS_TENANT_ID_IS_DELETED_IS_ACTIVE",
                schema: "IDENTITY",
                table: "DASHBOARD_PRESETS",
                columns: new[] { "TENANT_ID", "IS_DELETED", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                column: "LOGIN_THEME_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEME_PURCHASES_TENANT_ID_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "LOGIN_THEME_PURCHASES",
                columns: new[] { "TENANT_ID", "LOGIN_THEME_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_CATEGORY",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_ACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_LIKE_COUNT",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                columns: new[] { "IS_ACTIVE", "LIKE_COUNT" });

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_ACTIVE_USAGE_COUNT",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                columns: new[] { "IS_ACTIVE", "USAGE_COUNT" });

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_FEATURED",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_FEATURED");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_IS_NEW",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "IS_NEW");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_MIN_TIER_LEVEL",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "MIN_TIER_LEVEL");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_PRICING_TYPE",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "PRICING_TYPE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_SLUG",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "SLUG",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOGIN_THEMES_TARGET_INDUSTRY",
                schema: "IDENTITY",
                table: "LOGIN_THEMES",
                column: "TARGET_INDUSTRY");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_MENU_ITEM_ID_TENANT_ID_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                columns: new[] { "MENU_ITEM_ID", "TENANT_ID", "ADMIN_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"ADMIN_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_SCOPE",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "SCOPE");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_MENU_OVERRIDES_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_MENU_OVERRIDES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_ADMIN_ID_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                columns: new[] { "ADMIN_ID", "LOGIN_THEME_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "LOGIN_THEME_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANT_THEME_FAVORITES_TENANT_ID",
                schema: "IDENTITY",
                table: "TENANT_THEME_FAVORITES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_ADMIN_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "ADMIN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_LOGIN_THEME_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "LOGIN_THEME_ID");

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_TENANT_ID_APPLIED_AT",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                columns: new[] { "TENANT_ID", "APPLIED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_THEME_APPLY_LOGS_THEME_SLUG",
                schema: "IDENTITY",
                table: "THEME_APPLY_LOGS",
                column: "THEME_SLUG");
        }
    }
}
