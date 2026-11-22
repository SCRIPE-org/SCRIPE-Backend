using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Add_Universal_Workflow_Engine_And_Contact_Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "entity_type",
                schema: "crm",
                table: "crm_pipelines",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "deal"
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_default",
                schema: "crm",
                table: "crm_pipelines",
                type: "boolean",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "text",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "canvas_x",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "integer",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "canvas_y",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "integer",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "migrated_to_stage_id",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "sla_target_days",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "integer",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "status_category",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "in_progress"
            );

            migrationBuilder.AddColumn<bool>(
                name: "trigger_deal_conversion",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "entered_stage_at_utc",
                schema: "crm",
                table: "crm_leads",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "pipeline_id",
                schema: "crm",
                table: "crm_leads",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "stage_id",
                schema: "crm",
                table: "crm_leads",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "stage_key",
                schema: "crm",
                table: "crm_leads",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "stage_label_ar_snapshot",
                schema: "crm",
                table: "crm_leads",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "stage_label_en_snapshot",
                schema: "crm",
                table: "crm_leads",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text"
            );

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stakeholder_role = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false,
                        defaultValue: "DecisionMaker"
                    ),
                    is_primary = table.Column<bool>(
                        type: "boolean",
                        nullable: false,
                        defaultValue: false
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
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    from_stage_keys_json = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    to_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    direction = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false,
                        defaultValue: "forward"
                    ),
                    source_port = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    target_port = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    domain_event_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false,
                        defaultValue: "GenericEvent"
                    ),
                    triggers_json = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    properties_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_crm_pipeline_transitions", x => x.id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_transitions_crm_pipelines_pipeline_id",
                        column: x => x.pipeline_id,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    base_currency_code = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    default_deal_currency_code = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    auto_convert_amounts_to_base = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    show_dual_currency_badges = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    allow_user_currency_override = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    snapshot_exchange_rate_on_deal_creation = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    stage_gate_strictness = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    require_verified_party_on_proposal = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    require_close_notes_on_win = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    default_lead_source = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    sla_lead_response_hours = table.Column<int>(type: "integer", nullable: false),
                    stalled_deal_threshold_days = table.Column<int>(
                        type: "integer",
                        nullable: false
                    ),
                    duplicate_detection_mode = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    lead_auto_assignment_rule = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    enable_catalog_pricing_quote_handoff = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    enable_venue_academy_commercial_handoff = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    auto_create_work_items_on_stage_move = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    default_communication_channel = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    auto_sync_party_kernel_on_convert = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    custom_fields_config_json = table.Column<string>(type: "text", nullable: true),
                    default_deal_view_mode = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    default_pipeline_code = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    card_density = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    override_currency_code = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    default_deal_view_mode = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    default_pipeline_code = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    card_density = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    auto_convert_amounts_override = table.Column<bool>(
                        type: "boolean",
                        nullable: true
                    ),
                    show_dual_currency_badges_override = table.Column<bool>(
                        type: "boolean",
                        nullable: true
                    ),
                    daily_digest_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    stage_move_notifications_enabled = table.Column<bool>(
                        type: "boolean",
                        nullable: false
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_crm_user_preferences", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    operation = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    key_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    payload_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    snapshot_json = table.Column<string>(type: "text", nullable: true),
                    is_encrypted = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    completed_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    lease_expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_receipts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    rule_type_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    title_en = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    title_ar = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    configuration_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_crm_pipeline_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_rules_crm_pipeline_transitions_transition_id",
                        column: x => x.transition_id,
                        principalSchema: "crm",
                        principalTable: "crm_pipeline_transitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_pipeline_id_stage_key",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "pipeline_id", "stage_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id",
                schema: "crm",
                table: "crm_deal_contact_roles",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id_opportunity_id_contact_par~",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "tenant_id", "opportunity_id", "contact_party_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id_opportunity_id_stakeholder~",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "tenant_id", "opportunity_id", "stakeholder_role" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_tenant_id",
                schema: "crm",
                table: "crm_pipeline_rules",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_transition_id_category_sort_order",
                schema: "crm",
                table: "crm_pipeline_rules",
                columns: new[] { "transition_id", "category", "sort_order" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_pipeline_id_to_stage_key",
                schema: "crm",
                table: "crm_pipeline_transitions",
                columns: new[] { "pipeline_id", "to_stage_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_tenant_id",
                schema: "crm",
                table: "crm_pipeline_transitions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_tenant_id",
                schema: "crm",
                table: "crm_tenant_settings",
                column: "tenant_id",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_tenant_id",
                schema: "crm",
                table: "crm_user_preferences",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_tenant_id_user_id",
                schema: "crm",
                table: "crm_user_preferences",
                columns: new[] { "tenant_id", "user_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "crm",
                table: "idempotency_receipts",
                column: "expires_at_utc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "crm",
                table: "idempotency_receipts",
                columns: new[] { "tenant_id", "actor_key", "operation", "key_hash" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_deal_contact_roles", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_rules", schema: "crm");

            migrationBuilder.DropTable(name: "crm_tenant_settings", schema: "crm");

            migrationBuilder.DropTable(name: "crm_user_preferences", schema: "crm");

            migrationBuilder.DropTable(name: "idempotency_receipts", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_transitions", schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_tenant_id_pipeline_id_stage_key",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "entity_type", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(name: "is_default", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "canvas_x",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "canvas_y",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "migrated_to_stage_id",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "sla_target_days",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "status_category",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "trigger_deal_conversion",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "entered_stage_at_utc",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "pipeline_id", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "stage_id", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "stage_key", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "stage_label_ar_snapshot",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(
                name: "stage_label_en_snapshot",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(8000)",
                oldMaxLength: 8000
            );
        }
    }
}
