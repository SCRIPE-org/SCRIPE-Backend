using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial_CRM_Leads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "crm");

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    idempotency_key_hash = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    payload_hash = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    response_payload_json = table.Column<string>(type: "text", nullable: false),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    replay_count = table.Column<int>(type: "integer", nullable: false),
                    last_replayed_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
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
                    contact_name = table.Column<string>(type: "text", nullable: true),
                    company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    submission_company_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    submission_contact_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    email = table.Column<string>(
                        type: "character varying(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    submission_email = table.Column<string>(
                        type: "character varying(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    phone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    submission_phone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    notes = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    submission_message = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    source_code = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    source_reference = table.Column<string>(
                        type: "character varying(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    estimated_value = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    currency = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    disqualification_reason = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    disqualification_reason_code = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    qualification_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    qualified_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    qualified_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    disqualified_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    converted_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    verified_party_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_crm_leads", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legacy_table = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    legacy_id = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    crm_entity_type = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    crm_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    migrated_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_party_operation_correlations",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    crm_entity_type = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    crm_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_kind = table.Column<string>(
                        type: "character varying(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    correlated_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_party_operation_correlations", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_crm_pipelines", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_record_manager_grants",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    manager_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope_kind = table.Column<int>(type: "integer", nullable: false),
                    target_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_entity_type = table.Column<int>(type: "integer", nullable: true),
                    target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.id);
                }
            );

            migrationBuilder.Sql("DROP TABLE IF EXISTS crm.inbox_messages CASCADE;");
            migrationBuilder.Sql("DROP TABLE IF EXISTS crm.outbox_messages CASCADE;");

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "crm",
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
                name: "outbox_messages",
                schema: "crm",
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
                name: "crm_pipeline_stages",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    label_en = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    label_ar = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    probability_percent = table.Column<int>(type: "integer", nullable: true),
                    required_exit_fields_json = table.Column<string>(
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
                    table.PrimaryKey("PK_crm_pipeline_stages", x => x.id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_stages_crm_pipelines_pipeline_id",
                        column: x => x.pipeline_id,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_tenant_id",
                schema: "crm",
                table: "crm_idempotency_receipts",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_tenant_id_operation_key_idempotenc~",
                schema: "crm",
                table: "crm_idempotency_receipts",
                columns: new[] { "tenant_id", "operation_key", "idempotency_key_hash" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id",
                schema: "crm",
                table: "crm_leads",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_created_at",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_email",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "email" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_team_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_user_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_status",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_tenant_id",
                schema: "crm",
                table: "crm_legacy_origins",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_tenant_id_legacy_table_legacy_id",
                schema: "crm",
                table: "crm_legacy_origins",
                columns: new[] { "tenant_id", "legacy_table", "legacy_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_tenant_id",
                schema: "crm",
                table: "crm_party_operation_correlations",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_tenant_id_crm_entity_type_~",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "tenant_id", "crm_entity_type", "crm_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_tenant_id_party_id",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "tenant_id", "party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_pipeline_id_sort_order",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "pipeline_id", "sort_order" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_pipeline_id_stage_key",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "pipeline_id", "stage_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_tenant_id",
                schema: "crm",
                table: "crm_pipeline_stages",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_tenant_id",
                schema: "crm",
                table: "crm_pipelines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_tenant_id_key",
                schema: "crm",
                table: "crm_pipelines",
                columns: new[] { "tenant_id", "key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_tenant_id",
                schema: "crm",
                table: "crm_record_manager_grants",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_tenant_id_manager_user_id_revoked~",
                schema: "crm",
                table: "crm_record_manager_grants",
                columns: new[]
                {
                    "tenant_id",
                    "manager_user_id",
                    "revoked_at_utc",
                    "expires_at_utc",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "outbox_messages",
                column: "processed_on"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_idempotency_receipts", schema: "crm");

            migrationBuilder.DropTable(name: "crm_leads", schema: "crm");

            migrationBuilder.DropTable(name: "crm_legacy_origins", schema: "crm");

            migrationBuilder.DropTable(name: "crm_party_operation_correlations", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_stages", schema: "crm");

            migrationBuilder.DropTable(name: "crm_record_manager_grants", schema: "crm");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "crm");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipelines", schema: "crm");
        }
    }
}
