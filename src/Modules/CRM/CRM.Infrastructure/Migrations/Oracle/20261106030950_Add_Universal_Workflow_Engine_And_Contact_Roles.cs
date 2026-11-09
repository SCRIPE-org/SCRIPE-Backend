using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Add_Universal_Workflow_Engine_And_Contact_Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ENTITY_TYPE",
                schema: "crm",
                table: "crm_pipelines",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "deal"
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_DEFAULT",
                schema: "crm",
                table: "crm_pipelines",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipelines",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "CLOB",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "CANVAS_X",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "NUMBER(10)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "CANVAS_Y",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "NUMBER(10)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "MIGRATED_TO_STAGE_ID",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "SLA_TARGET_DAYS",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "NUMBER(10)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "STATUS_CATEGORY",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "in_progress"
            );

            migrationBuilder.AddColumn<bool>(
                name: "TRIGGER_DEAL_CONVERSION",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ENTERED_STAGE_AT_UTC",
                schema: "crm",
                table: "crm_leads",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PIPELINE_ID",
                schema: "crm",
                table: "crm_leads",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "STAGE_ID",
                schema: "crm",
                table: "crm_leads",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "STAGE_KEY",
                schema: "crm",
                table: "crm_leads",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "STAGE_LABEL_AR_SNAPSHOT",
                schema: "crm",
                table: "crm_leads",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "STAGE_LABEL_EN_SNAPSHOT",
                schema: "crm",
                table: "crm_leads",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTACT_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAKEHOLDER_ROLE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false,
                        defaultValue: "DecisionMaker"
                    ),
                    IS_PRIMARY = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false,
                        defaultValue: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    FROM_STAGE_KEYS_JSON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    TO_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    DIRECTION = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false,
                        defaultValue: "forward"
                    ),
                    SOURCE_PORT = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    TARGET_PORT = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    DOMAIN_EVENT_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false,
                        defaultValue: "GenericEvent"
                    ),
                    TRIGGERS_JSON = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PROPERTIES_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_transitions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_transitions_crm_pipelines_PIPELINE_ID",
                        column: x => x.PIPELINE_ID,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BASE_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    DEFAULT_DEAL_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    AUTO_CONVERT_AMOUNTS_TO_BASE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    SHOW_DUAL_CURRENCY_BADGES = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    ALLOW_USER_CURRENCY_OVERRIDE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    SNAPSHOT_EXCHANGE_RATE_ON_DEAL_CREATION = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    STAGE_GATE_STRICTNESS = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    REQUIRE_VERIFIED_PARTY_ON_PROPOSAL = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    REQUIRE_CLOSE_NOTES_ON_WIN = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    DEFAULT_LEAD_SOURCE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SLA_LEAD_RESPONSE_HOURS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    STALLED_DEAL_THRESHOLD_DAYS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    DUPLICATE_DETECTION_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    LEAD_AUTO_ASSIGNMENT_RULE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ENABLE_CATALOG_PRICING_QUOTE_HANDOFF = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    ENABLE_VENUE_ACADEMY_COMMERCIAL_HANDOFF = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    AUTO_CREATE_WORK_ITEMS_ON_STAGE_MOVE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    DEFAULT_COMMUNICATION_CHANNEL = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    AUTO_SYNC_PARTY_KERNEL_ON_CONVERT = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    CUSTOM_FIELDS_CONFIG_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    DEFAULT_DEAL_VIEW_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    DEFAULT_PIPELINE_CODE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    CARD_DENSITY = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OVERRIDE_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DEFAULT_DEAL_VIEW_MODE = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    DEFAULT_PIPELINE_CODE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    CARD_DENSITY = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    AUTO_CONVERT_AMOUNTS_OVERRIDE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: true
                    ),
                    SHOW_DUAL_CURRENCY_BADGES_OVERRIDE = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: true
                    ),
                    DAILY_DIGEST_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STAGE_MOVE_NOTIFICATIONS_ENABLED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_user_preferences", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    OPERATION = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TRANSITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    RULE_TYPE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TITLE_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TITLE_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    CONFIGURATION_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_rules", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_rules_crm_pipeline_transitions_TRANSITION_ID",
                        column: x => x.TRANSITION_ID,
                        principalSchema: "crm",
                        principalTable: "crm_pipeline_transitions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_PIPELINE_ID_STAGE_KEY",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "STAGE_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID",
                schema: "crm",
                table: "crm_deal_contact_roles",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID_OPPORTUNITY_ID_CONTACT_PARTY_ID",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "CONTACT_PARTY_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID_OPPORTUNITY_ID_STAKEHOLDER_ROLE",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "STAKEHOLDER_ROLE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TENANT_ID",
                schema: "crm",
                table: "crm_pipeline_rules",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TRANSITION_ID_CATEGORY_SORT_ORDER",
                schema: "crm",
                table: "crm_pipeline_rules",
                columns: new[] { "TRANSITION_ID", "CATEGORY", "SORT_ORDER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_PIPELINE_ID_TO_STAGE_KEY",
                schema: "crm",
                table: "crm_pipeline_transitions",
                columns: new[] { "PIPELINE_ID", "TO_STAGE_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_TENANT_ID",
                schema: "crm",
                table: "crm_pipeline_transitions",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_TENANT_ID",
                schema: "crm",
                table: "crm_tenant_settings",
                column: "TENANT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TENANT_ID",
                schema: "crm",
                table: "crm_user_preferences",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TENANT_ID_USER_ID",
                schema: "crm",
                table: "crm_user_preferences",
                columns: new[] { "TENANT_ID", "USER_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "crm",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "crm",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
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

            migrationBuilder.DropTable(name: "IDEMPOTENCY_RECEIPTS", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_transitions", schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TENANT_ID_PIPELINE_ID_STAGE_KEY",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "ENTITY_TYPE", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(name: "IS_DEFAULT", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "CANVAS_X",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "CANVAS_Y",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "MIGRATED_TO_STAGE_ID",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "SLA_TARGET_DAYS",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "STATUS_CATEGORY",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "TRIGGER_DEAL_CONVERSION",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "ENTERED_STAGE_AT_UTC",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "PIPELINE_ID", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "STAGE_ID", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "STAGE_KEY", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "STAGE_LABEL_AR_SNAPSHOT",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(
                name: "STAGE_LABEL_EN_SNAPSHOT",
                schema: "crm",
                table: "crm_leads"
            );
        }
    }
}
