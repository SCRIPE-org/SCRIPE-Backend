using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "customfields");

            migrationBuilder.CreateTable(
                name: "custom_field_encryption_audit_logs",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_key_version = table.Column<int>(type: "integer", nullable: false),
                    actor_id = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ip_address = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    user_agent = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    timestamp = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_custom_field_encryption_audit_logs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "custom_field_migration_sessions",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    from_platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    to_platform_key_id = table.Column<int>(type: "integer", nullable: false),
                    from_tenant_version = table.Column<int>(type: "integer", nullable: false),
                    to_tenant_version = table.Column<int>(type: "integer", nullable: false),
                    total_records = table.Column<int>(type: "integer", nullable: false),
                    processed_records = table.Column<int>(type: "integer", nullable: false),
                    failed_records = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    error_message = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    row_version = table.Column<byte[]>(type: "bytea", nullable: false),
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
                    table.PrimaryKey("PK_custom_field_migration_sessions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "custom_field_tenant_encryption_keys",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    active_version = table.Column<int>(type: "integer", nullable: false),
                    encrypted_tenant_secret = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    provider_type = table.Column<int>(type: "integer", nullable: false),
                    external_key_arn = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    last_rotated_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_rotated_by = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    row_version = table.Column<byte[]>(type: "bytea", nullable: false),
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
                    table.PrimaryKey("PK_custom_field_tenant_encryption_keys", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "custom_fields",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_globally_available = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
                    ),
                    entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    placeholder_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    placeholder_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    value_type = table.Column<int>(type: "integer", nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    options = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    options_ar = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    reference_target_entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    validator_kind = table.Column<int>(type: "integer", nullable: true),
                    validator_param = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    sensitivity = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 0
                    ),
                    is_exportable = table.Column<bool>(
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
                    table.PrimaryKey("PK_custom_fields", x => x.id);
                    table.CheckConstraint(
                        "CK_custom_fields_tenant_scope",
                        "\"tenant_id\" IS NULL OR \"is_globally_available\" = FALSE"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "extensible_entity_types",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    owning_module = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    display_name_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    display_name_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    permission_resource = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    has_frontend_screen = table.Column<bool>(type: "boolean", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_extensible_entity_types", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "field_groups",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    stable_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_field_groups", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "field_value_snapshots",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    job_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_field_value_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prior_state_json = table.Column<string>(type: "text", nullable: false),
                    captured_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_field_value_snapshots", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "customfields",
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
                name: "option_sets",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stable_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    description = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    is_system_managed = table.Column<bool>(type: "boolean", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_sets", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "customfields",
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
                name: "custom_field_values",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    custom_field_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    owner_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_text = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    value_number = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    value_boolean = table.Column<bool>(type: "boolean", nullable: true),
                    value_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    value_date_only = table.Column<DateOnly>(type: "date", nullable: true),
                    value_time_zone_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    value_long_text = table.Column<string>(type: "text", nullable: true),
                    value_currency_code = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    value_target_entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    value_target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_custom_field_values", x => x.id);
                    table.ForeignKey(
                        name: "FK_custom_field_values_custom_fields_custom_field_id",
                        column: x => x.custom_field_id,
                        principalSchema: "customfields",
                        principalTable: "custom_fields",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "field_definitions",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    stable_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    is_searchable = table.Column<bool>(type: "boolean", nullable: false),
                    is_exportable = table.Column<bool>(type: "boolean", nullable: false),
                    sensitivity = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    field_group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    current_version_number = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: true
                    ),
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
                    table.PrimaryKey("PK_field_definitions", x => x.id);
                    table.ForeignKey(
                        name: "FK_field_definitions_field_groups_field_group_id",
                        column: x => x.field_group_id,
                        principalSchema: "customfields",
                        principalTable: "field_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "option_set_versions",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    option_set_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    published_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_set_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_option_set_versions_option_sets_option_set_id",
                        column: x => x.option_set_id,
                        principalSchema: "customfields",
                        principalTable: "option_sets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "field_versions",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    option_set_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    value_type = table.Column<int>(type: "integer", nullable: false),
                    config_json = table.Column<string>(type: "text", nullable: true),
                    placeholder_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    placeholder_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    effective_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    effective_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_field_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_field_versions_field_definitions_field_definition_id",
                        column: x => x.field_definition_id,
                        principalSchema: "customfields",
                        principalTable: "field_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_field_versions_option_set_versions_option_set_version_id",
                        column: x => x.option_set_version_id,
                        principalSchema: "customfields",
                        principalTable: "option_set_versions",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "option_set_items",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    option_set_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    color = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_set_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_option_set_items_option_set_versions_option_set_version_id",
                        column: x => x.option_set_version_id,
                        principalSchema: "customfields",
                        principalTable: "option_set_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "field_visibility_rules",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    field_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rule_type = table.Column<int>(type: "integer", nullable: false),
                    expression_json = table.Column<string>(type: "text", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_field_visibility_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_field_visibility_rules_field_versions_field_version_id",
                        column: x => x.field_version_id,
                        principalSchema: "customfields",
                        principalTable: "field_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "field_options",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    field_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    option_set_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    label_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    color = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    icon_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_field_options", x => x.id);
                    table.ForeignKey(
                        name: "FK_field_options_field_versions_field_version_id",
                        column: x => x.field_version_id,
                        principalSchema: "customfields",
                        principalTable: "field_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_field_options_option_set_items_option_set_item_id",
                        column: x => x.option_set_item_id,
                        principalSchema: "customfields",
                        principalTable: "option_set_items",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "entity_field_values",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    owner_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_text = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    value_number = table.Column<decimal>(
                        type: "numeric(18,6)",
                        precision: 18,
                        scale: 6,
                        nullable: true
                    ),
                    value_boolean = table.Column<bool>(type: "boolean", nullable: true),
                    value_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    value_date_only = table.Column<DateOnly>(type: "date", nullable: true),
                    value_time_zone_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    value_long_text = table.Column<string>(type: "text", nullable: true),
                    value_currency_code = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    value_target_entity_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    value_target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    value_option_id = table.Column<Guid>(type: "uuid", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_entity_field_values", x => x.id);
                    table.ForeignKey(
                        name: "FK_entity_field_values_field_definitions_field_definition_id",
                        column: x => x.field_definition_id,
                        principalSchema: "customfields",
                        principalTable: "field_definitions",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_entity_field_values_field_options_value_option_id",
                        column: x => x.value_option_id,
                        principalSchema: "customfields",
                        principalTable: "field_options",
                        principalColumn: "id"
                    );
                    table.ForeignKey(
                        name: "FK_entity_field_values_field_versions_field_version_id",
                        column: x => x.field_version_id,
                        principalSchema: "customfields",
                        principalTable: "field_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "entity_field_value_options",
                schema: "customfields",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entity_field_value_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    option_label_snapshot = table.Column<string>(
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
                    table.PrimaryKey("PK_entity_field_value_options", x => x.id);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.entity_field_value_id,
                        principalSchema: "customfields",
                        principalTable: "entity_field_values",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.field_option_id,
                        principalSchema: "customfields",
                        principalTable: "field_options",
                        principalColumn: "id"
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_actor_id_timestamp",
                schema: "customfields",
                table: "custom_field_encryption_audit_logs",
                columns: new[] { "actor_id", "timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_tenant_id",
                schema: "customfields",
                table: "custom_field_encryption_audit_logs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_encryption_audit_logs_tenant_id_field_definiti~",
                schema: "customfields",
                table: "custom_field_encryption_audit_logs",
                columns: new[] { "tenant_id", "field_definition_id", "timestamp" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_started_at",
                schema: "customfields",
                table: "custom_field_migration_sessions",
                column: "started_at"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_tenant_id",
                schema: "customfields",
                table: "custom_field_migration_sessions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_migration_sessions_tenant_id_status",
                schema: "customfields",
                table: "custom_field_migration_sessions",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_code",
                schema: "customfields",
                table: "custom_field_tenant_encryption_keys",
                column: "tenant_code"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_id",
                schema: "customfields",
                table: "custom_field_tenant_encryption_keys",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_tenant_encryption_keys_tenant_id_status",
                schema: "customfields",
                table: "custom_field_tenant_encryption_keys",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_values_custom_field_id",
                schema: "customfields",
                table: "custom_field_values",
                column: "custom_field_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_values_tenant_id",
                schema: "customfields",
                table: "custom_field_values",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_values_tenant_id_entity_type_key_owner_entity_~",
                schema: "customfields",
                table: "custom_field_values",
                columns: new[]
                {
                    "tenant_id",
                    "entity_type_key",
                    "owner_entity_id",
                    "custom_field_id",
                },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_values_value_target_entity_type_key_value_targ~",
                schema: "customfields",
                table: "custom_field_values",
                columns: new[] { "value_target_entity_type_key", "value_target_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_fields_tenant_id",
                schema: "customfields",
                table: "custom_fields",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_custom_fields_tenant_id_entity_type_key_key",
                schema: "customfields",
                table: "custom_fields",
                columns: new[] { "tenant_id", "entity_type_key", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                schema: "customfields",
                table: "entity_field_value_options",
                columns: new[] { "entity_field_value_id", "field_option_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                schema: "customfields",
                table: "entity_field_value_options",
                column: "field_option_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                schema: "customfields",
                table: "entity_field_value_options",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_field_definition_id",
                schema: "customfields",
                table: "entity_field_values",
                column: "field_definition_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_field_version_id",
                schema: "customfields",
                table: "entity_field_values",
                column: "field_version_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_tenant_id",
                schema: "customfields",
                table: "entity_field_values",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_tenant_id_entity_type_key_owner_entity_~",
                schema: "customfields",
                table: "entity_field_values",
                columns: new[]
                {
                    "tenant_id",
                    "entity_type_key",
                    "owner_entity_id",
                    "field_definition_id",
                },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_value_option_id",
                schema: "customfields",
                table: "entity_field_values",
                column: "value_option_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_value_target_entity_type_key_value_targ~",
                schema: "customfields",
                table: "entity_field_values",
                columns: new[] { "value_target_entity_type_key", "value_target_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_extensible_entity_types_key",
                schema: "customfields",
                table: "extensible_entity_types",
                column: "key",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_definitions_field_group_id",
                schema: "customfields",
                table: "field_definitions",
                column: "field_group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_definitions_tenant_id",
                schema: "customfields",
                table: "field_definitions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_definitions_tenant_id_entity_type_key_stable_key",
                schema: "customfields",
                table: "field_definitions",
                columns: new[] { "tenant_id", "entity_type_key", "stable_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_groups_tenant_id",
                schema: "customfields",
                table: "field_groups",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_groups_tenant_id_entity_type_key_stable_key",
                schema: "customfields",
                table: "field_groups",
                columns: new[] { "tenant_id", "entity_type_key", "stable_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_options_field_version_id_key",
                schema: "customfields",
                table: "field_options",
                columns: new[] { "field_version_id", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_options_field_version_id_option_set_item_id",
                schema: "customfields",
                table: "field_options",
                columns: new[] { "field_version_id", "option_set_item_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_options_option_set_item_id",
                schema: "customfields",
                table: "field_options",
                column: "option_set_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_options_tenant_id",
                schema: "customfields",
                table: "field_options",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_value_snapshots_expires_at_utc",
                schema: "customfields",
                table: "field_value_snapshots",
                column: "expires_at_utc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_value_snapshots_job_run_id",
                schema: "customfields",
                table: "field_value_snapshots",
                column: "job_run_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_value_snapshots_tenant_id",
                schema: "customfields",
                table: "field_value_snapshots",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_versions_field_definition_id_status",
                schema: "customfields",
                table: "field_versions",
                columns: new[] { "field_definition_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_versions_field_definition_id_version_number",
                schema: "customfields",
                table: "field_versions",
                columns: new[] { "field_definition_id", "version_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_versions_option_set_version_id",
                schema: "customfields",
                table: "field_versions",
                column: "option_set_version_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_versions_tenant_id",
                schema: "customfields",
                table: "field_versions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_visibility_rules_field_version_id_priority",
                schema: "customfields",
                table: "field_visibility_rules",
                columns: new[] { "field_version_id", "priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_field_visibility_rules_tenant_id",
                schema: "customfields",
                table: "field_visibility_rules",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customfields_InboxMessages_ProcessedOn",
                schema: "customfields",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_set_items_option_set_version_id_key",
                schema: "customfields",
                table: "option_set_items",
                columns: new[] { "option_set_version_id", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_set_items_tenant_id",
                schema: "customfields",
                table: "option_set_items",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_option_set_id_status",
                schema: "customfields",
                table: "option_set_versions",
                columns: new[] { "option_set_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_option_set_id_version_number",
                schema: "customfields",
                table: "option_set_versions",
                columns: new[] { "option_set_id", "version_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_tenant_id",
                schema: "customfields",
                table: "option_set_versions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_sets_tenant_id",
                schema: "customfields",
                table: "option_sets",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_option_sets_tenant_id_stable_key",
                schema: "customfields",
                table: "option_sets",
                columns: new[] { "tenant_id", "stable_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_customfields_OutboxMessages_ProcessedOn",
                schema: "customfields",
                table: "outbox_messages",
                column: "processed_on"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "custom_field_encryption_audit_logs",
                schema: "customfields"
            );

            migrationBuilder.DropTable(
                name: "custom_field_migration_sessions",
                schema: "customfields"
            );

            migrationBuilder.DropTable(
                name: "custom_field_tenant_encryption_keys",
                schema: "customfields"
            );

            migrationBuilder.DropTable(name: "custom_field_values", schema: "customfields");

            migrationBuilder.DropTable(name: "entity_field_value_options", schema: "customfields");

            migrationBuilder.DropTable(name: "extensible_entity_types", schema: "customfields");

            migrationBuilder.DropTable(name: "field_value_snapshots", schema: "customfields");

            migrationBuilder.DropTable(name: "field_visibility_rules", schema: "customfields");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "customfields");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "customfields");

            migrationBuilder.DropTable(name: "custom_fields", schema: "customfields");

            migrationBuilder.DropTable(name: "entity_field_values", schema: "customfields");

            migrationBuilder.DropTable(name: "field_options", schema: "customfields");

            migrationBuilder.DropTable(name: "field_versions", schema: "customfields");

            migrationBuilder.DropTable(name: "option_set_items", schema: "customfields");

            migrationBuilder.DropTable(name: "field_definitions", schema: "customfields");

            migrationBuilder.DropTable(name: "option_set_versions", schema: "customfields");

            migrationBuilder.DropTable(name: "field_groups", schema: "customfields");

            migrationBuilder.DropTable(name: "option_sets", schema: "customfields");
        }
    }
}
