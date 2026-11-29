using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "identity");

            migrationBuilder.CreateTable(
                name: "audit_logs",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    http_method = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    entity_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    entity_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    old_values = table.Column<string>(type: "text", nullable: true),
                    new_values = table.Column<string>(type: "text", nullable: true),
                    changed_properties = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    username = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_admin = table.Column<bool>(type: "boolean", nullable: false),
                    ip_address = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    user_agent = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    correlation_id = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    duration_ms = table.Column<long>(type: "bigint", nullable: true),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    error_message = table.Column<string>(type: "text", nullable: true),
                    timestamp = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    metadata = table.Column<string>(type: "text", nullable: true),
                    module_tag = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_logs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "identity",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "login_themes",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    long_description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    author_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    version = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    category = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    target_industry = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    tags_json = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    preview_image_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    preview_dark_image_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    thumbnail_image_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    screenshots_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    accent_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    theme_data_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    theme_schema_version = table.Column<int>(type: "integer", nullable: false),
                    is_free = table.Column<bool>(type: "boolean", nullable: false),
                    pricing_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    min_tier_level = table.Column<int>(type: "integer", nullable: false),
                    is_also_buyable = table.Column<bool>(type: "boolean", nullable: false),
                    price = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    price_currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_featured = table.Column<bool>(type: "boolean", nullable: false),
                    featured_until = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_new = table.Column<bool>(type: "boolean", nullable: false),
                    like_count = table.Column<int>(type: "integer", nullable: false),
                    usage_count = table.Column<int>(type: "integer", nullable: false),
                    compatible_layouts = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    has_dark_mode = table.Column<bool>(type: "boolean", nullable: false),
                    has_accessibility_preset = table.Column<bool>(type: "boolean", nullable: false),
                    has_content_blocks = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    published_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deprecated_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deprecation_notice = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    replaced_by_slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_login_themes", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "notification_preferences",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    category = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    quiet_hours_start = table.Column<TimeSpan>(type: "interval", nullable: true),
                    quiet_hours_end = table.Column<TimeSpan>(type: "interval", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_preferences", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictApplications",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    ApplicationType = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ClientId = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ClientSecret = table.Column<string>(type: "text", nullable: true),
                    ClientType = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConcurrencyToken = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    ConsentType = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    DisplayName = table.Column<string>(type: "text", nullable: true),
                    DisplayNames = table.Column<string>(type: "text", nullable: true),
                    JsonWebKeySet = table.Column<string>(type: "text", nullable: true),
                    Permissions = table.Column<string>(type: "text", nullable: true),
                    PostLogoutRedirectUris = table.Column<string>(type: "text", nullable: true),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    RedirectUris = table.Column<string>(type: "text", nullable: true),
                    Requirements = table.Column<string>(type: "text", nullable: true),
                    Settings = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictApplications", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictScopes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyToken = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Descriptions = table.Column<string>(type: "text", nullable: true),
                    DisplayName = table.Column<string>(type: "text", nullable: true),
                    DisplayNames = table.Column<string>(type: "text", nullable: true),
                    Name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    Resources = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictScopes", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "permissions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    action = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    default_scope = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    description_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    description_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    name_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    category = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    required_module = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    required_feature = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    platform_only = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_permissions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "signup_sessions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    @ref = table.Column<string>(
                        name: "ref",
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subscription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    email = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    billing_cycle = table.Column<int>(type: "integer", nullable: false),
                    currency = table.Column<int>(type: "integer", nullable: false),
                    default_locale = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    active_checkout_session_id = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        rowVersion: true,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_signup_sessions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "system_settings",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    default_theme_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    layout_catalog_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    slot_registry_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    login_branding_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    slot_config_json = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    draft_branding_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    default_company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    default_logo_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    default_favicon_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    default_login_headline = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    default_login_subtitle = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    default_primary_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    default_secondary_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    default_terms_of_service_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    default_privacy_policy_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    dashboard_theme_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    draft_dashboard_theme_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    settings_version = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_system_settings", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "tenants",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    parent_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    hierarchy_level = table.Column<int>(type: "integer", nullable: false),
                    hierarchy_path = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    address = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    country_code = table.Column<string>(
                        type: "character varying(2)",
                        maxLength: 2,
                        nullable: true
                    ),
                    time_zone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    edition_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    edition_end_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_suspended = table.Column<bool>(type: "boolean", nullable: false),
                    suspension_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    suspension_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenants", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenants_tenants_parent_tenant_id",
                        column: x => x.parent_tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "user_notifications",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    body = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    category = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    is_read = table.Column<bool>(type: "boolean", nullable: false),
                    read_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    action_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    metadata_json = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_notifications", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "workspaces",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    name_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    icon = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: true
                    ),
                    is_enabled = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: true
                    ),
                    color_hue = table.Column<int>(type: "integer", nullable: true),
                    color_chroma = table.Column<double>(type: "double precision", nullable: true),
                    type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Admin"
                    ),
                    context_scope = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false,
                        defaultValue: "Both"
                    ),
                    feature_flag = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    home_route = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    platform_home_route = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    required_permission = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workspaces", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "login_theme_purchases",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchased_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paid_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    transaction_ref = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    purchased_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_refunded = table.Column<bool>(type: "boolean", nullable: false),
                    refunded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictAuthorizations",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    ApplicationId = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    Scopes = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "character varying(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictAuthorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictAuthorizations_OpenIddictApplications_Application~",
                        column: x => x.ApplicationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "admins",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    last_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    phone_number = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    email = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    username = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    password_hash = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_super_admin = table.Column<bool>(type: "boolean", nullable: false),
                    is_protected = table.Column<bool>(type: "boolean", nullable: false),
                    is_last_super_admin_in_tenant = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    deactivation_reason = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    is_account_activated = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    must_change_password = table.Column<bool>(type: "boolean", nullable: false),
                    account_setup_token_hash = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    account_setup_token_expiry = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    magic_link_token_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    magic_link_token_expiry = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    password_reset_token_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    password_reset_token_expiry = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_login_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    failed_login_attempts = table.Column<int>(type: "integer", nullable: false),
                    lockout_end = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    password_last_changed = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    profile_image_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    username_last_changed = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_two_factor_enabled = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    two_factor_secret = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    backup_codes_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    last_two_factor_code_used = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    last_two_factor_code_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    admin_settings_json = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    is_processing_restricted = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admins", x => x.id);
                    table.ForeignKey(
                        name: "FK_admins_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "dashboard_presets",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    category = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    theme_data_json = table.Column<string>(
                        type: "character varying(50000)",
                        maxLength: 50000,
                        nullable: true
                    ),
                    accent_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    preview_image_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    tags_json = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "identity_providers",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    slug = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    protocol = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    authority = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    authorization_endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    token_endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    user_information_endpoint = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    client_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    client_secret_encrypted = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    scopes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    redirect_uri = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    saml_idp_entity_id = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    saml_sso_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    saml_certificate = table.Column<string>(type: "text", nullable: true),
                    claim_mapping_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    enabled_for_admins = table.Column<bool>(type: "boolean", nullable: false),
                    enabled_for_users = table.Column<bool>(type: "boolean", nullable: false),
                    icon_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    button_color = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    button_label = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_identity_providers", x => x.id);
                    table.ForeignKey(
                        name: "FK_identity_providers_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "o_auth_applications",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    client_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    client_secret_hash = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    client_type = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    redirect_uris_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    post_logout_redirect_uris_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    allowed_scopes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    allowed_grant_types = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    protocol = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    saml_sp_entity_id = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    saml_acs_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    saml_sp_certificate = table.Column<string>(type: "text", nullable: true),
                    require_consent = table.Column<bool>(type: "boolean", nullable: false),
                    require_pkce = table.Column<bool>(type: "boolean", nullable: false),
                    logo_uri = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    access_token_lifetime_minutes = table.Column<int>(
                        type: "integer",
                        nullable: false
                    ),
                    refresh_token_lifetime_days = table.Column<int>(
                        type: "integer",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_o_auth_applications", x => x.id);
                    table.ForeignKey(
                        name: "FK_o_auth_applications_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "roles",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    description_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    description_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    is_deletable = table.Column<bool>(type: "boolean", nullable: false),
                    is_permission_locked = table.Column<bool>(type: "boolean", nullable: false),
                    is_tenant_super_admin = table.Column<bool>(type: "boolean", nullable: false),
                    is_default_role = table.Column<bool>(type: "boolean", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_roles_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_domain",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    domain = table.Column<string>(
                        type: "character varying(253)",
                        maxLength: 253,
                        nullable: false
                    ),
                    type = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    is_verified = table.Column<bool>(type: "boolean", nullable: false),
                    verification_token = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    verified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    redirect_to = table.Column<string>(
                        type: "character varying(253)",
                        maxLength: 253,
                        nullable: true
                    ),
                    redirect_status_code = table.Column<int>(type: "integer", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_domain", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_domain_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_permissions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_by = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_permissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_permissions_permissions_permission_id",
                        column: x => x.permission_id,
                        principalSchema: "identity",
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_tenant_permissions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_settings",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    venue_operator_scope_mode = table.Column<int>(type: "integer", nullable: false),
                    max_admins = table.Column<int>(type: "integer", nullable: false),
                    max_roles = table.Column<int>(type: "integer", nullable: false),
                    max_sub_tenants = table.Column<int>(type: "integer", nullable: false),
                    password_min_length = table.Column<int>(type: "integer", nullable: false),
                    password_require_uppercase = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    password_require_number = table.Column<bool>(type: "boolean", nullable: false),
                    password_require_special = table.Column<bool>(type: "boolean", nullable: false),
                    password_expiry_days = table.Column<int>(type: "integer", nullable: true),
                    login_lockout_threshold = table.Column<int>(type: "integer", nullable: false),
                    login_lockout_minutes = table.Column<int>(type: "integer", nullable: false),
                    require2_f_a = table.Column<bool>(type: "boolean", nullable: false),
                    audit_retention_days = table.Column<int>(type: "integer", nullable: false),
                    audit_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    logo_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    primary_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    secondary_color = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    favicon_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    login_headline = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    login_subtitle = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    identity_provider_mode = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    login_branding_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    dashboard_theme_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    draft_dashboard_theme_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    allowed_layouts_json = table.Column<string>(
                        type: "character varying(5000)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    allow_admin_theme_override = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    allowed_admin_settings_json = table.Column<string>(
                        type: "character varying(5000)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    draft_branding_json = table.Column<string>(
                        type: "character varying(20000)",
                        maxLength: 20000,
                        nullable: true
                    ),
                    login_text_overrides_json = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    custom_features_json = table.Column<string>(
                        type: "character varying(5000)",
                        maxLength: 5000,
                        nullable: true
                    ),
                    slot_config_json = table.Column<string>(
                        type: "character varying(10000)",
                        maxLength: 10000,
                        nullable: true
                    ),
                    auth_pages_branding_json = table.Column<string>(
                        type: "character varying(15000)",
                        maxLength: 15000,
                        nullable: true
                    ),
                    draft_auth_pages_branding_json = table.Column<string>(
                        type: "character varying(15000)",
                        maxLength: 15000,
                        nullable: true
                    ),
                    terms_of_service_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    privacy_policy_url = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    settings_version = table.Column<int>(type: "integer", nullable: false),
                    is_safe_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_settings", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_settings_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "user_groups",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    description_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    description_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_groups_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "users",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    last_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    middle_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    birth_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    email = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    national_id = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    gender = table.Column<int>(type: "integer", nullable: true),
                    image_path = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    country = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    government = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    city = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    phone_number = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    username = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    password_hash = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    providers = table.Column<int>(type: "integer", nullable: false),
                    is_email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    is_phone_verified = table.Column<bool>(type: "boolean", nullable: false),
                    last_login_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    failed_login_attempts = table.Column<int>(type: "integer", nullable: false),
                    lockout_end = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    two_factor_secret = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_two_factor_enabled = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    backup_codes_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    last_two_factor_code_used = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    last_two_factor_code_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_processing_restricted = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.id);
                    table.ForeignKey(
                        name: "FK_users_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "menu_items",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    name_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    href = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    icon = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    order = table.Column<int>(type: "integer", nullable: false),
                    parent_menu_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    tenant_scope_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    requires_platform_context = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    requires_tenant_context = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    feature_flag = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_system = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_menu_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_menu_items_menu_items_parent_menu_item_id",
                        column: x => x.parent_menu_item_id,
                        principalSchema: "identity",
                        principalTable: "menu_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_menu_items_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "identity",
                        principalTable: "workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OpenIddictTokens",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    ApplicationId = table.Column<string>(type: "text", nullable: true),
                    AuthorizationId = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyToken = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    CreationDate = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    ExpirationDate = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    Payload = table.Column<string>(type: "text", nullable: true),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    RedemptionDate = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    ReferenceId = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Status = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Subject = table.Column<string>(
                        type: "character varying(400)",
                        maxLength: 400,
                        nullable: true
                    ),
                    Type = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenIddictTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictApplications",
                        principalColumn: "Id"
                    );
                    table.ForeignKey(
                        name: "FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalSchema: "identity",
                        principalTable: "OpenIddictAuthorizations",
                        principalColumn: "Id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "admin_passkeys",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    credential_id = table.Column<string>(
                        type: "character varying(1024)",
                        maxLength: 1024,
                        nullable: false
                    ),
                    public_key = table.Column<string>(
                        type: "character varying(2048)",
                        maxLength: 2048,
                        nullable: false
                    ),
                    signature_counter = table.Column<long>(type: "bigint", nullable: false),
                    aaguid = table.Column<string>(
                        type: "character varying(36)",
                        maxLength: 36,
                        nullable: true
                    ),
                    device_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    attestation_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    transports = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    last_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_discoverable = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_passkeys", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_passkeys_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "admin_workspace_pins",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    pinned_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_workspace_pins", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_workspace_pins_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_admin_workspace_pins_workspaces_workspace_id",
                        column: x => x.workspace_id,
                        principalSchema: "identity",
                        principalTable: "workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "operational_scope_grants",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_kind = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    granted_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_revoked = table.Column<bool>(type: "boolean", nullable: false),
                    revoked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operational_scope_grants", x => x.id);
                    table.ForeignKey(
                        name: "FK_operational_scope_grants_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_operational_scope_grants_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "qr_login_sessions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_token = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    initiator_ip = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    initiator_user_agent = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    approved_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    access_token = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    refresh_token_value = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    token_expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_qr_login_sessions", x => x.id);
                    table.ForeignKey(
                        name: "FK_qr_login_sessions_admins_approved_by_admin_id",
                        column: x => x.approved_by_admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "scope_grants",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    granted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    granted_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_revoked = table.Column<bool>(type: "boolean", nullable: false),
                    revoked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scope_grants", x => x.id);
                    table.ForeignKey(
                        name: "FK_scope_grants_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_scope_grants_permissions_permission_id",
                        column: x => x.permission_id,
                        principalSchema: "identity",
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "settings_audit_logs",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    previous_value_json = table.Column<string>(type: "text", nullable: true),
                    new_value_json = table.Column<string>(type: "text", nullable: true),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    changed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_settings_audit_logs_admins_changed_by_admin_id",
                        column: x => x.changed_by_admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_settings_audit_logs_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_memberships",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_role_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    granted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    granted_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_memberships", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_memberships_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_tenant_memberships_tenants_member_tenant_id",
                        column: x => x.member_tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_theme_favorites",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    favorited_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_theme_favorites", x => x.id);
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalSchema: "identity",
                        principalTable: "login_themes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_tenant_theme_favorites_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "theme_apply_logs",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    theme_slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    applied_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    previous_theme_slug = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    was_published = table.Column<bool>(type: "boolean", nullable: false),
                    merge_mode = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_theme_apply_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalSchema: "identity",
                        principalTable: "login_themes",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_theme_apply_logs_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "web_authn_challenges",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    challenge = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ceremony_type = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_used = table.Column<bool>(type: "boolean", nullable: false),
                    origin = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_web_authn_challenges", x => x.id);
                    table.ForeignKey(
                        name: "FK_web_authn_challenges_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "admin_roles",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    inherit_to_children = table.Column<bool>(type: "boolean", nullable: false),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    assigned_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_roles_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_admin_roles_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_admin_roles_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "role_permissions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_override = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    restricted_fields_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_permissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_permissions_permissions_permission_id",
                        column: x => x.permission_id,
                        principalSchema: "identity",
                        principalTable: "permissions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_role_permissions_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "admin_user_groups",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_user_groups", x => x.id);
                    table.ForeignKey(
                        name: "FK_admin_user_groups_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_admin_user_groups_user_groups_user_group_id",
                        column: x => x.user_group_id,
                        principalSchema: "identity",
                        principalTable: "user_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "user_group_restrictions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    restricted_fields_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_group_restrictions", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_group_restrictions_user_groups_user_group_id",
                        column: x => x.user_group_id,
                        principalSchema: "identity",
                        principalTable: "user_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "user_group_roles",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_group_roles", x => x.id);
                    table.ForeignKey(
                        name: "FK_user_group_roles_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_user_group_roles_user_groups_user_group_id",
                        column: x => x.user_group_id,
                        principalSchema: "identity",
                        principalTable: "user_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "device_registrations",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    device_identifier = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    device_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    platform = table.Column<string>(
                        type: "character varying(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    push_token = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    registered_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    last_seen_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_revoked = table.Column<bool>(type: "boolean", nullable: false),
                    revoked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_device_registrations", x => x.id);
                    table.ForeignKey(
                        name: "FK_device_registrations_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_device_registrations_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "external_logins",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    provider_name = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    provider_key = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    email = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    display_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    identity_provider_id = table.Column<Guid>(type: "uuid", nullable: true),
                    linked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    last_used_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_external_logins", x => x.id);
                    table.ForeignKey(
                        name: "FK_external_logins_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_external_logins_identity_providers_identity_provider_id",
                        column: x => x.identity_provider_id,
                        principalSchema: "identity",
                        principalTable: "identity_providers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_external_logins_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "otp_codes",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    purpose = table.Column<int>(type: "integer", nullable: false),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    max_attempts = table.Column<int>(type: "integer", nullable: false),
                    is_used = table.Column<bool>(type: "boolean", nullable: false),
                    email = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_otp_codes", x => x.id);
                    table.ForeignKey(
                        name: "FK_otp_codes_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_otp_codes_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    impersonator_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    token = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    expires_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    revoked_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    replaced_by_token = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    revoked_reason = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    device_info = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ip_address = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    stay_signed_in = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.id);
                    table.ForeignKey(
                        name: "FK_refresh_tokens_admins_admin_id",
                        column: x => x.admin_id,
                        principalSchema: "identity",
                        principalTable: "admins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_refresh_tokens_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "role_menu_items",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_visible = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_menu_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_role_menu_items_menu_items_menu_item_id",
                        column: x => x.menu_item_id,
                        principalSchema: "identity",
                        principalTable: "menu_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_role_menu_items_roles_role_id",
                        column: x => x.role_id,
                        principalSchema: "identity",
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tenant_menu_overrides",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scope = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    name_en_override = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    name_ar_override = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    order_override = table.Column<int>(type: "integer", nullable: true),
                    parent_menu_item_id_override = table.Column<Guid>(type: "uuid", nullable: true),
                    is_hidden = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_admin_id",
                schema: "identity",
                table: "admin_passkeys",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_passkeys_credential_id",
                schema: "identity",
                table: "admin_passkeys",
                column: "credential_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_admin_id",
                schema: "identity",
                table: "admin_roles",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_admin_id_role_id_tenant_id",
                schema: "identity",
                table: "admin_roles",
                columns: new[] { "admin_id", "role_id", "tenant_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_expires_at",
                schema: "identity",
                table: "admin_roles",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_is_deleted",
                schema: "identity",
                table: "admin_roles",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_role_id",
                schema: "identity",
                table: "admin_roles",
                column: "role_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_roles_tenant_id",
                schema: "identity",
                table: "admin_roles",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_user_groups_admin_id",
                schema: "identity",
                table: "admin_user_groups",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_user_groups_admin_id_user_group_id",
                schema: "identity",
                table: "admin_user_groups",
                columns: new[] { "admin_id", "user_group_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_user_groups_is_deleted",
                schema: "identity",
                table: "admin_user_groups",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_user_groups_user_group_id",
                schema: "identity",
                table: "admin_user_groups",
                column: "user_group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id",
                schema: "identity",
                table: "admin_workspace_pins",
                columns: new[] { "admin_id", "tenant_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id_workspace_id",
                schema: "identity",
                table: "admin_workspace_pins",
                columns: new[] { "admin_id", "tenant_id", "workspace_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_workspace_id",
                schema: "identity",
                table: "admin_workspace_pins",
                column: "workspace_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_account_setup_token_hash",
                schema: "identity",
                table: "admins",
                column: "account_setup_token_hash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_email",
                schema: "identity",
                table: "admins",
                column: "email"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_is_active",
                schema: "identity",
                table: "admins",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_is_deleted",
                schema: "identity",
                table: "admins",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_magic_link_token_hash",
                schema: "identity",
                table: "admins",
                column: "magic_link_token_hash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_password_reset_token_hash",
                schema: "identity",
                table: "admins",
                column: "password_reset_token_hash"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_tenant_id",
                schema: "identity",
                table: "admins",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_tenant_id_email",
                schema: "identity",
                table: "admins",
                columns: new[] { "tenant_id", "email" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_tenant_id_is_active_is_deleted",
                schema: "identity",
                table: "admins",
                columns: new[] { "tenant_id", "is_active", "is_deleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_admins_username",
                schema: "identity",
                table: "admins",
                column: "username",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_correlation_id",
                schema: "identity",
                table: "audit_logs",
                column: "correlation_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_endpoint_timestamp",
                schema: "identity",
                table: "audit_logs",
                columns: new[] { "endpoint", "timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_event_type",
                schema: "identity",
                table: "audit_logs",
                column: "event_type"
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_event_type_timestamp",
                schema: "identity",
                table: "audit_logs",
                columns: new[] { "event_type", "timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_tenant_id",
                schema: "identity",
                table: "audit_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_tenant_id_timestamp",
                schema: "identity",
                table: "audit_logs",
                columns: new[] { "tenant_id", "timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_timestamp",
                schema: "identity",
                table: "audit_logs",
                column: "timestamp"
            );

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_user_id",
                schema: "identity",
                table: "audit_logs",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_category",
                schema: "identity",
                table: "dashboard_presets",
                column: "category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_deleted",
                schema: "identity",
                table: "dashboard_presets",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_system",
                schema: "identity",
                table: "dashboard_presets",
                column: "is_system"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_slug",
                schema: "identity",
                table: "dashboard_presets",
                column: "slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id",
                schema: "identity",
                table: "dashboard_presets",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id_is_deleted_is_active",
                schema: "identity",
                table: "dashboard_presets",
                columns: new[] { "tenant_id", "is_deleted", "is_active" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_device_registrations_admin_id",
                schema: "identity",
                table: "device_registrations",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_device_registrations_device_identifier",
                schema: "identity",
                table: "device_registrations",
                column: "device_identifier",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_device_registrations_is_deleted",
                schema: "identity",
                table: "device_registrations",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_device_registrations_user_id",
                schema: "identity",
                table: "device_registrations",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_admin_id",
                schema: "identity",
                table: "external_logins",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_identity_provider_id",
                schema: "identity",
                table: "external_logins",
                column: "identity_provider_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_provider_name_provider_key",
                schema: "identity",
                table: "external_logins",
                columns: new[] { "provider_name", "provider_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_user_id",
                schema: "identity",
                table: "external_logins",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_providers_enabled_for_admins",
                schema: "identity",
                table: "identity_providers",
                column: "enabled_for_admins"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_providers_enabled_for_users",
                schema: "identity",
                table: "identity_providers",
                column: "enabled_for_users"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_providers_slug_tenant_id",
                schema: "identity",
                table: "identity_providers",
                columns: new[] { "slug", "tenant_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_providers_tenant_id",
                schema: "identity",
                table: "identity_providers",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_InboxMessages_ProcessedOn",
                schema: "identity",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_login_theme_id",
                schema: "identity",
                table: "login_theme_purchases",
                column: "login_theme_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id",
                schema: "identity",
                table: "login_theme_purchases",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id_login_theme_id",
                schema: "identity",
                table: "login_theme_purchases",
                columns: new[] { "tenant_id", "login_theme_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_category",
                schema: "identity",
                table: "login_themes",
                column: "category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active",
                schema: "identity",
                table: "login_themes",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_like_count",
                schema: "identity",
                table: "login_themes",
                columns: new[] { "is_active", "like_count" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_active_usage_count",
                schema: "identity",
                table: "login_themes",
                columns: new[] { "is_active", "usage_count" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_featured",
                schema: "identity",
                table: "login_themes",
                column: "is_featured"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_is_new",
                schema: "identity",
                table: "login_themes",
                column: "is_new"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_min_tier_level",
                schema: "identity",
                table: "login_themes",
                column: "min_tier_level"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_pricing_type",
                schema: "identity",
                table: "login_themes",
                column: "pricing_type"
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_slug",
                schema: "identity",
                table: "login_themes",
                column: "slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_target_industry",
                schema: "identity",
                table: "login_themes",
                column: "target_industry"
            );

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_is_deleted",
                schema: "identity",
                table: "menu_items",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_parent_menu_item_id",
                schema: "identity",
                table: "menu_items",
                column: "parent_menu_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_slug",
                schema: "identity",
                table: "menu_items",
                column: "slug",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_menu_items_workspace_id",
                schema: "identity",
                table: "menu_items",
                column: "workspace_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_notification_preferences_user_id_channel_category",
                schema: "identity",
                table: "notification_preferences",
                columns: new[] { "user_id", "channel", "category" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_o_auth_applications_client_id",
                schema: "identity",
                table: "o_auth_applications",
                column: "client_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_o_auth_applications_tenant_id",
                schema: "identity",
                table: "o_auth_applications",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictApplications_ClientId",
                schema: "identity",
                table: "OpenIddictApplications",
                column: "ClientId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type",
                schema: "identity",
                table: "OpenIddictAuthorizations",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictScopes_Name",
                schema: "identity",
                table: "OpenIddictScopes",
                column: "Name",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ApplicationId_Status_Subject_Type",
                schema: "identity",
                table: "OpenIddictTokens",
                columns: new[] { "ApplicationId", "Status", "Subject", "Type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_AuthorizationId",
                schema: "identity",
                table: "OpenIddictTokens",
                column: "AuthorizationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OpenIddictTokens_ReferenceId",
                schema: "identity",
                table: "OpenIddictTokens",
                column: "ReferenceId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_scope_grants_admin_id_tenant_id_target_kind_tar~",
                schema: "identity",
                table: "operational_scope_grants",
                columns: new[] { "admin_id", "tenant_id", "target_kind", "target_id", "is_revoked" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_scope_grants_expires_at",
                schema: "identity",
                table: "operational_scope_grants",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_scope_grants_is_deleted",
                schema: "identity",
                table: "operational_scope_grants",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_operational_scope_grants_tenant_id",
                schema: "identity",
                table: "operational_scope_grants",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_admin_id",
                schema: "identity",
                table: "otp_codes",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_email_purpose_expires_at",
                schema: "identity",
                table: "otp_codes",
                columns: new[] { "email", "purpose", "expires_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_expires_at",
                schema: "identity",
                table: "otp_codes",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_otp_codes_user_id",
                schema: "identity",
                table: "otp_codes",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_identity_OutboxMessages_ProcessedOn",
                schema: "identity",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_permissions_category",
                schema: "identity",
                table: "permissions",
                column: "category"
            );

            migrationBuilder.CreateIndex(
                name: "IX_permissions_required_feature",
                schema: "identity",
                table: "permissions",
                column: "required_feature"
            );

            migrationBuilder.CreateIndex(
                name: "IX_permissions_required_module",
                schema: "identity",
                table: "permissions",
                column: "required_module"
            );

            migrationBuilder.CreateIndex(
                name: "IX_permissions_resource_action",
                schema: "identity",
                table: "permissions",
                columns: new[] { "resource", "action" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_qr_login_sessions_approved_by_admin_id",
                schema: "identity",
                table: "qr_login_sessions",
                column: "approved_by_admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_qr_login_sessions_expires_at",
                schema: "identity",
                table: "qr_login_sessions",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_qr_login_sessions_session_token",
                schema: "identity",
                table: "qr_login_sessions",
                column: "session_token",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_qr_login_sessions_status",
                schema: "identity",
                table: "qr_login_sessions",
                column: "status"
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_admin_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_expires_at",
                schema: "identity",
                table: "refresh_tokens",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_token",
                schema: "identity",
                table: "refresh_tokens",
                column: "token",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_user_id",
                schema: "identity",
                table: "refresh_tokens",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_menu_items_menu_item_id",
                schema: "identity",
                table: "role_menu_items",
                column: "menu_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_menu_items_role_id",
                schema: "identity",
                table: "role_menu_items",
                column: "role_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_menu_items_role_id_menu_item_id",
                schema: "identity",
                table: "role_menu_items",
                columns: new[] { "role_id", "menu_item_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_permissions_is_deleted",
                schema: "identity",
                table: "role_permissions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_permissions_permission_id",
                schema: "identity",
                table: "role_permissions",
                column: "permission_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_role_permissions_role_id_permission_id",
                schema: "identity",
                table: "role_permissions",
                columns: new[] { "role_id", "permission_id" },
                unique: true,
                filter: "\"is_deleted\" = false"
            );

            migrationBuilder.CreateIndex(
                name: "IX_roles_code_tenant_id",
                schema: "identity",
                table: "roles",
                columns: new[] { "code", "tenant_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_roles_is_deleted",
                schema: "identity",
                table: "roles",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_roles_tenant_id",
                schema: "identity",
                table: "roles",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_roles_tenant_id_is_deleted",
                schema: "identity",
                table: "roles",
                columns: new[] { "tenant_id", "is_deleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_admin_id",
                schema: "identity",
                table: "scope_grants",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_admin_id_permission_id_is_revoked",
                schema: "identity",
                table: "scope_grants",
                columns: new[] { "admin_id", "permission_id", "is_revoked" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_expires_at",
                schema: "identity",
                table: "scope_grants",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_is_deleted",
                schema: "identity",
                table: "scope_grants",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_scope_grants_permission_id",
                schema: "identity",
                table: "scope_grants",
                column: "permission_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_changed_by_admin_id",
                schema: "identity",
                table: "settings_audit_logs",
                column: "changed_by_admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id",
                schema: "identity",
                table: "settings_audit_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id_changed_at",
                schema: "identity",
                table: "settings_audit_logs",
                columns: new[] { "tenant_id", "changed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_settings_audit_logs_tenant_id_version_number",
                schema: "identity",
                table: "settings_audit_logs",
                columns: new[] { "tenant_id", "version_number" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_sessions_active_checkout_session_id",
                schema: "identity",
                table: "signup_sessions",
                column: "active_checkout_session_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_sessions_ref",
                schema: "identity",
                table: "signup_sessions",
                column: "ref",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_sessions_status_expires_at",
                schema: "identity",
                table: "signup_sessions",
                columns: new[] { "status", "expires_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_signup_sessions_tenant_id",
                schema: "identity",
                table: "signup_sessions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_domain_domain",
                schema: "identity",
                table: "tenant_domain",
                column: "domain",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_domain_tenant_id",
                schema: "identity",
                table: "tenant_domain",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_domain_tenant_id_is_primary",
                schema: "identity",
                table: "tenant_domain",
                columns: new[] { "tenant_id", "is_primary" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_admin_id",
                schema: "identity",
                table: "tenant_memberships",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_admin_id_member_tenant_id",
                schema: "identity",
                table: "tenant_memberships",
                columns: new[] { "admin_id", "member_tenant_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_expires_at",
                schema: "identity",
                table: "tenant_memberships",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_is_deleted",
                schema: "identity",
                table: "tenant_memberships",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_memberships_member_tenant_id",
                schema: "identity",
                table: "tenant_memberships",
                column: "member_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_admin_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_menu_item_id_tenant_id_admin_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                columns: new[] { "menu_item_id", "tenant_id", "admin_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_scope",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "scope"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_menu_overrides_tenant_id",
                schema: "identity",
                table: "tenant_menu_overrides",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_permissions_permission_id",
                schema: "identity",
                table: "tenant_permissions",
                column: "permission_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_permissions_tenant_id",
                schema: "identity",
                table: "tenant_permissions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_permissions_tenant_id_permission_id",
                schema: "identity",
                table: "tenant_permissions",
                columns: new[] { "tenant_id", "permission_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_settings_tenant_id",
                schema: "identity",
                table: "tenant_settings",
                column: "tenant_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_admin_id_login_theme_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                columns: new[] { "admin_id", "login_theme_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_login_theme_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "login_theme_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenant_theme_favorites_tenant_id",
                schema: "identity",
                table: "tenant_theme_favorites",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_code",
                schema: "identity",
                table: "tenants",
                column: "code",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_hierarchy_path",
                schema: "identity",
                table: "tenants",
                column: "hierarchy_path"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_is_deleted",
                schema: "identity",
                table: "tenants",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_is_deleted_hierarchy_path",
                schema: "identity",
                table: "tenants",
                columns: new[] { "is_deleted", "hierarchy_path" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_is_deleted_parent_tenant_id",
                schema: "identity",
                table: "tenants",
                columns: new[] { "is_deleted", "parent_tenant_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_parent_tenant_id",
                schema: "identity",
                table: "tenants",
                column: "parent_tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_admin_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "admin_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_login_theme_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "login_theme_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id",
                schema: "identity",
                table: "theme_apply_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_tenant_id_applied_at",
                schema: "identity",
                table: "theme_apply_logs",
                columns: new[] { "tenant_id", "applied_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_theme_apply_logs_theme_slug",
                schema: "identity",
                table: "theme_apply_logs",
                column: "theme_slug"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_restrictions_is_deleted",
                schema: "identity",
                table: "user_group_restrictions",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_restrictions_user_group_id",
                schema: "identity",
                table: "user_group_restrictions",
                column: "user_group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_roles_is_deleted",
                schema: "identity",
                table: "user_group_roles",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_roles_role_id",
                schema: "identity",
                table: "user_group_roles",
                column: "role_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_roles_user_group_id",
                schema: "identity",
                table: "user_group_roles",
                column: "user_group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_group_roles_user_group_id_role_id",
                schema: "identity",
                table: "user_group_roles",
                columns: new[] { "user_group_id", "role_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_groups_is_active",
                schema: "identity",
                table: "user_groups",
                column: "is_active"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_groups_is_deleted",
                schema: "identity",
                table: "user_groups",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_groups_tenant_id",
                schema: "identity",
                table: "user_groups",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_groups_tenant_id_code",
                schema: "identity",
                table: "user_groups",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_notifications_created_at",
                schema: "identity",
                table: "user_notifications",
                column: "created_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_user_notifications_user_id_is_read_created_at",
                schema: "identity",
                table: "user_notifications",
                columns: new[] { "user_id", "is_read", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_email",
                schema: "identity",
                table: "users",
                column: "email",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_is_deleted",
                schema: "identity",
                table: "users",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_phone_number",
                schema: "identity",
                table: "users",
                column: "phone_number"
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_tenant_id",
                schema: "identity",
                table: "users",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_tenant_id_is_active_is_deleted",
                schema: "identity",
                table: "users",
                columns: new[] { "tenant_id", "is_active", "is_deleted" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_users_username",
                schema: "identity",
                table: "users",
                column: "username",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_web_authn_challenges_admin_id_ceremony_type",
                schema: "identity",
                table: "web_authn_challenges",
                columns: new[] { "admin_id", "ceremony_type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_web_authn_challenges_expires_at",
                schema: "identity",
                table: "web_authn_challenges",
                column: "expires_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_workspaces_is_deleted",
                schema: "identity",
                table: "workspaces",
                column: "is_deleted"
            );

            migrationBuilder.CreateIndex(
                name: "IX_workspaces_is_enabled",
                schema: "identity",
                table: "workspaces",
                column: "is_enabled"
            );

            migrationBuilder.CreateIndex(
                name: "IX_workspaces_key",
                schema: "identity",
                table: "workspaces",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_workspaces_sort_order",
                schema: "identity",
                table: "workspaces",
                column: "sort_order"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "admin_passkeys", schema: "identity");

            migrationBuilder.DropTable(name: "admin_roles", schema: "identity");

            migrationBuilder.DropTable(name: "admin_user_groups", schema: "identity");

            migrationBuilder.DropTable(name: "admin_workspace_pins", schema: "identity");

            migrationBuilder.DropTable(name: "audit_logs", schema: "identity");

            migrationBuilder.DropTable(name: "dashboard_presets", schema: "identity");

            migrationBuilder.DropTable(name: "device_registrations", schema: "identity");

            migrationBuilder.DropTable(name: "external_logins", schema: "identity");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "identity");

            migrationBuilder.DropTable(name: "login_theme_purchases", schema: "identity");

            migrationBuilder.DropTable(name: "notification_preferences", schema: "identity");

            migrationBuilder.DropTable(name: "o_auth_applications", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictScopes", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictTokens", schema: "identity");

            migrationBuilder.DropTable(name: "operational_scope_grants", schema: "identity");

            migrationBuilder.DropTable(name: "otp_codes", schema: "identity");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "identity");

            migrationBuilder.DropTable(name: "qr_login_sessions", schema: "identity");

            migrationBuilder.DropTable(name: "refresh_tokens", schema: "identity");

            migrationBuilder.DropTable(name: "role_menu_items", schema: "identity");

            migrationBuilder.DropTable(name: "role_permissions", schema: "identity");

            migrationBuilder.DropTable(name: "scope_grants", schema: "identity");

            migrationBuilder.DropTable(name: "settings_audit_logs", schema: "identity");

            migrationBuilder.DropTable(name: "signup_sessions", schema: "identity");

            migrationBuilder.DropTable(name: "system_settings", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_domain", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_memberships", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_menu_overrides", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_permissions", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_settings", schema: "identity");

            migrationBuilder.DropTable(name: "tenant_theme_favorites", schema: "identity");

            migrationBuilder.DropTable(name: "theme_apply_logs", schema: "identity");

            migrationBuilder.DropTable(name: "user_group_restrictions", schema: "identity");

            migrationBuilder.DropTable(name: "user_group_roles", schema: "identity");

            migrationBuilder.DropTable(name: "user_notifications", schema: "identity");

            migrationBuilder.DropTable(name: "web_authn_challenges", schema: "identity");

            migrationBuilder.DropTable(name: "identity_providers", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictAuthorizations", schema: "identity");

            migrationBuilder.DropTable(name: "users", schema: "identity");

            migrationBuilder.DropTable(name: "menu_items", schema: "identity");

            migrationBuilder.DropTable(name: "permissions", schema: "identity");

            migrationBuilder.DropTable(name: "login_themes", schema: "identity");

            migrationBuilder.DropTable(name: "roles", schema: "identity");

            migrationBuilder.DropTable(name: "user_groups", schema: "identity");

            migrationBuilder.DropTable(name: "admins", schema: "identity");

            migrationBuilder.DropTable(name: "OpenIddictApplications", schema: "identity");

            migrationBuilder.DropTable(name: "workspaces", schema: "identity");

            migrationBuilder.DropTable(name: "tenants", schema: "identity");
        }
    }
}
