using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RetireLegacyCustomizationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dashboard_presets",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "login_theme_purchases",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "tenant_menu_overrides",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "tenant_theme_favorites",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "theme_apply_logs",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "login_themes",
                schema: "identity");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "dashboard_presets",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    accent_color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    preview_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tags_json = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    theme_data_json = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dashboard_presets", x => x.id);
                    table.ForeignKey(
                        name: "FK_dashboard_presets_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "login_themes",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    accent_color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    author_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    compatible_layouts = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deprecated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deprecation_notice = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    featured_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    has_accessibility_preset = table.Column<bool>(type: "boolean", nullable: false),
                    has_content_blocks = table.Column<bool>(type: "boolean", nullable: false),
                    has_dark_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_also_buyable = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_featured = table.Column<bool>(type: "boolean", nullable: false),
                    is_free = table.Column<bool>(type: "boolean", nullable: false),
                    is_new = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    like_count = table.Column<int>(type: "integer", nullable: false),
                    long_description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    min_tier_level = table.Column<int>(type: "integer", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    preview_dark_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    preview_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    pricing_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    replaced_by_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    screenshots_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tags_json = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    target_industry = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    theme_data_json = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    theme_schema_version = table.Column<int>(type: "integer", nullable: false),
                    thumbnail_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    usage_count = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_login_themes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_menu_overrides",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_hidden = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    name_ar_override = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    name_en_override = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    order_override = table.Column<int>(type: "integer", nullable: true),
                    parent_menu_item_id_override = table.Column<Guid>(type: "uuid", nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    scope = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_menu_overrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_menu_overrides_menu_items_menu_item_id",
                        column: x => x.menu_item_id,
                        principalSchema: "identity",
                        principalTable: "menu_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "login_theme_purchases",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_refunded = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    purchased_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    purchased_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_ref = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_login_theme_purchases", x => x.id);
                    table.ForeignKey(
                        name: "FK_login_theme_purchases_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalSchema: "identity",
                        principalTable: "login_themes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tenant_theme_favorites",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    favorited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_theme_favorites", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalSchema: "identity",
                        principalTable: "login_themes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "theme_apply_logs",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applied_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    merge_mode = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    previous_theme_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    theme_slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    was_published = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_theme_apply_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalSchema: "identity",
                        principalTable: "login_themes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_category",
                schema: "identity",
                table: "dashboard_presets",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_deleted",
                schema: "identity",
                table: "dashboard_presets",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_system",
                schema: "identity",
                table: "dashboard_presets",
                column: "is_system");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_slug",
                schema: "identity",
                table: "dashboard_presets",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id",
                schema: "identity",
                table: "dashboard_presets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id_is_deleted_is_active",
                schema: "identity",
                table: "dashboard_presets",
                columns: new[] { "tenant_id", "is_deleted", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_login_theme_id",
                schema: "identity",
                table: "login_theme_purchases",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id",
                schema: "identity",
                table: "login_theme_purchases",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id_login_theme_id",
                schema: "identity",
                table: "login_theme_purchases",
                columns: new[] { "tenant_id", "login_theme_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_category",
                schema: "identity",
                table: "login_themes",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active",
                schema: "identity",
                table: "login_themes",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_like_count",
                schema: "identity",
                table: "login_themes",
                columns: new[] { "is_active", "like_count" });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_usage_count",
                schema: "identity",
                table: "login_themes",
                columns: new[] { "is_active", "usage_count" });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_featured",
                schema: "identity",
                table: "login_themes",
                column: "is_featured");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_new",
                schema: "identity",
                table: "login_themes",
                column: "is_new");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_min_tier_level",
                schema: "identity",
                table: "login_themes",
                column: "min_tier_level");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_pricing_type",
                schema: "identity",
                table: "login_themes",
                column: "pricing_type");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_slug",
                schema: "identity",
                table: "login_themes",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_target_industry",
                schema: "identity",
                table: "login_themes",
                column: "target_industry");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_admin_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_menu_item_id_tenant_id_admin_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                columns: new[] { "menu_item_id", "tenant_id", "admin_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_scope",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "scope");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_tenant_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id_login_theme_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                columns: new[] { "admin_id", "login_theme_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_login_theme_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_tenant_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_admin_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_login_theme_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id_applied_at",
                schema: "identity",
                table: "theme_apply_logs",
                columns: new[] { "tenant_id", "applied_at" });

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_theme_slug",
                schema: "identity",
                table: "theme_apply_logs",
                column: "theme_slug");
        }
    }
}
