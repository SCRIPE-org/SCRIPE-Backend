using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "crm");

            migrationBuilder.CreateTable(
                name: "crm_account_contact_refs",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canonical_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_type_snapshot = table.Column<int>(type: "integer", nullable: false),
                    commercial_tier_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    preferred_currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commercial_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_account_contact_refs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_approval_decisions",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    transition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    to_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    role_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    approver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    amount_snapshot = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    decision_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    payload_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    decided_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_contact_operation_correlations",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    crm_entity_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    crm_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canonical_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlation_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    correlated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_contact_operation_correlations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canonical_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stakeholder_role = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: "DecisionMaker"),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    idempotency_key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    payload_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    payload_version = table.Column<int>(type: "integer", nullable: false),
                    target_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    response_payload_json = table.Column<string>(type: "character varying(64000)", maxLength: 64000, nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    replay_count = table.Column<int>(type: "integer", nullable: false),
                    last_replayed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    contact_name = table.Column<string>(type: "text", nullable: true),
                    company_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    submission_company_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    submission_contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    submission_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    submission_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    submission_message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    source_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    source_reference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    estimated_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "SAR"),
                    disqualification_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    disqualification_reason_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    qualification_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    qualified_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    qualified_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    disqualified_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    qualification_decision = table.Column<int>(type: "integer", nullable: true),
                    organization_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    person_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    verified_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stage_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    stage_label_en_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    stage_label_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    entered_stage_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_leads", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legacy_table = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    legacy_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    crm_entity_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    crm_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    migrated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    canonical_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    stage_label_en_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    stage_label_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    pipeline_version_snapshot = table.Column<int>(type: "integer", nullable: false),
                    last_active_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deal_kind = table.Column<int>(type: "integer", nullable: false),
                    hq_outcome_kind = table.Column<int>(type: "integer", nullable: true),
                    target_existing_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estimated_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "SAR"),
                    target_close_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    loss_reason_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    competitor_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    close_notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    approval_evidence_ref = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    closed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_create_source = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    direct_create_rationale = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    exit_checklist_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    primary_contact_role = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    solution_fit_confirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_opportunity_stage_history",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_version = table.Column<int>(type: "integer", nullable: false),
                    from_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    to_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    from_stage_label_en_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    from_stage_label_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    to_stage_label_en_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    to_stage_label_ar_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    from_status = table.Column<int>(type: "integer", nullable: false),
                    to_status = table.Column<int>(type: "integer", nullable: false),
                    transition_kind = table.Column<int>(type: "integer", nullable: false),
                    used_stage_override = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_person_contact_refs",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    primary_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    job_title_snapshot = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    department_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commercial_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_person_contact_refs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    principal_kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    principal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    access_level = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    entity_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "deal"),
                    is_default = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    access_mode = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    properties_json = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: true),
                    transitions_json = table.Column<string>(type: "character varying(64000)", maxLength: 64000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipelines", x => x.id);
                });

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
                    granted_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    base_currency_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    default_deal_currency_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    auto_convert_amounts_to_base = table.Column<bool>(type: "boolean", nullable: false),
                    show_dual_currency_badges = table.Column<bool>(type: "boolean", nullable: false),
                    allow_user_currency_override = table.Column<bool>(type: "boolean", nullable: false),
                    snapshot_exchange_rate_on_deal_creation = table.Column<bool>(type: "boolean", nullable: false),
                    stage_gate_strictness = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    require_verified_contact_on_proposal = table.Column<bool>(type: "boolean", nullable: false),
                    require_close_notes_on_win = table.Column<bool>(type: "boolean", nullable: false),
                    default_lead_source = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sla_lead_response_hours = table.Column<int>(type: "integer", nullable: false),
                    stalled_deal_threshold_days = table.Column<int>(type: "integer", nullable: false),
                    duplicate_detection_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    lead_auto_assignment_rule = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    enable_catalog_pricing_quote_handoff = table.Column<bool>(type: "boolean", nullable: false),
                    enable_venue_academy_commercial_handoff = table.Column<bool>(type: "boolean", nullable: false),
                    auto_create_work_items_on_stage_move = table.Column<bool>(type: "boolean", nullable: false),
                    default_communication_channel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    auto_sync_contacts_on_convert = table.Column<bool>(type: "boolean", nullable: false),
                    custom_fields_config_json = table.Column<string>(type: "text", nullable: true),
                    default_deal_view_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    default_pipeline_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    card_density = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    lead_visibility_default = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    opportunity_visibility_default = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    account_visibility_default = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    contact_visibility_default = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    activity_visibility_default = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    default_inbound_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    override_currency_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    default_deal_view_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    default_pipeline_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    card_density = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    auto_convert_amounts_override = table.Column<bool>(type: "boolean", nullable: true),
                    show_dual_currency_badges_override = table.Column<bool>(type: "boolean", nullable: true),
                    daily_digest_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    stage_move_notifications_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_user_preferences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    operation = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    payload_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    snapshot_json = table.Column<string>(type: "text", nullable: true),
                    is_encrypted = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    lease_expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_receipts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "crm",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    processed_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    processed_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    canonical_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    activity_kind = table.Column<int>(type: "integer", nullable: false),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    body_text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    metadata_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    work_item_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    communication_ref_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contains_pii = table.Column<bool>(type: "boolean", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_display_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_contact_refs_account_id",
                        column: x => x.account_id,
                        principalSchema: "crm",
                        principalTable: "crm_account_contact_refs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_lead_id",
                        column: x => x.lead_id,
                        principalSchema: "crm",
                        principalTable: "crm_leads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_opportunity_id",
                        column: x => x.opportunity_id,
                        principalSchema: "crm",
                        principalTable: "crm_opportunities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_stages",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    label_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    probability_percent = table.Column<int>(type: "integer", nullable: true),
                    required_exit_fields_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    status_category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "in_progress"),
                    sla_target_days = table.Column<int>(type: "integer", nullable: true),
                    canvas_x = table.Column<int>(type: "integer", nullable: true),
                    canvas_y = table.Column<int>(type: "integer", nullable: true),
                    properties_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    migrated_to_stage_id = table.Column<Guid>(type: "uuid", nullable: true),
                    trigger_deal_conversion = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    from_stage_keys_json = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    to_stage_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    direction = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "forward"),
                    source_port = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    target_port = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    domain_event_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "GenericEvent"),
                    triggers_json = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    properties_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    rule_type_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    title_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    configuration_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_tenant_id",
                schema: "crm",
                table: "crm_account_contact_refs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_tenant_id_canonical_contact_id",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "tenant_id", "canonical_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "tenant_id", "owner_team_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "tenant_id", "owner_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "tenant_id", "opportunity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_tenant_id_opportunity_id_to_stage_ke~",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "tenant_id", "opportunity_id", "to_stage_key", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "tenant_id", "opportunity_id", "from_stage_key", "to_stage_key", "decided_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_tenant_id",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_tenant_id_canonical_cont~",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                columns: new[] { "tenant_id", "canonical_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_tenant_id_crm_entity_typ~",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                columns: new[] { "tenant_id", "crm_entity_type", "crm_entity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id",
                schema: "crm",
                table: "crm_deal_contact_roles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id_opportunity_id_canonical_c~",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "tenant_id", "opportunity_id", "canonical_contact_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_tenant_id_opportunity_id_stakeholder~",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "tenant_id", "opportunity_id", "stakeholder_role" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_tenant_id",
                schema: "crm",
                table: "crm_idempotency_receipts",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_tenant_id_operation_key_idempotenc~",
                schema: "crm",
                table: "crm_idempotency_receipts",
                columns: new[] { "tenant_id", "operation_key", "idempotency_key_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_user_id", "stage_key" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id",
                schema: "crm",
                table: "crm_leads",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_converted_account_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "converted_account_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_created_at",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_email",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "email" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_organization_contact_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "organization_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_team_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_person_contact_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "person_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_pipeline_id_stage_key",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "pipeline_id", "stage_key" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_status",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_tenant_id",
                schema: "crm",
                table: "crm_legacy_origins",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_tenant_id_legacy_table_legacy_id",
                schema: "crm",
                table: "crm_legacy_origins",
                columns: new[] { "tenant_id", "legacy_table", "legacy_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "pipeline_id", "owner_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "pipeline_id", "stage_key" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id",
                schema: "crm",
                table: "crm_opportunities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_account_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "account_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_canonical_contact_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "canonical_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_currency_code_status",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "currency_code", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_lead_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "lead_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "owner_team_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "owner_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_status_stage_key",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "status", "stage_key" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id_occurred_at_utc",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "tenant_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "tenant_id", "opportunity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_tenant_id",
                schema: "crm",
                table: "crm_person_contact_refs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "tenant_id", "owner_team_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "tenant_id", "owner_user_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_tenant_id_person_contact_id",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "tenant_id", "person_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_tenant_id_primary_account_id",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "tenant_id", "primary_account_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_tenant_id_pipeline_id",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "tenant_id", "pipeline_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_tenant_id_principal_kind_principal_id_p~",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "tenant_id", "principal_kind", "principal_id", "pipeline_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_tenant_id",
                schema: "crm",
                table: "crm_pipeline_rules",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_transition_id_category_sort_order",
                schema: "crm",
                table: "crm_pipeline_rules",
                columns: new[] { "transition_id", "category", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_pipeline_id_sort_order",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "pipeline_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_pipeline_id_stage_key",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "pipeline_id", "stage_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_tenant_id",
                schema: "crm",
                table: "crm_pipeline_stages",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_pipeline_id_to_stage_key",
                schema: "crm",
                table: "crm_pipeline_transitions",
                columns: new[] { "pipeline_id", "to_stage_key" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_tenant_id",
                schema: "crm",
                table: "crm_pipeline_transitions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_tenant_id",
                schema: "crm",
                table: "crm_pipelines",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_tenant_id_key",
                schema: "crm",
                table: "crm_pipelines",
                columns: new[] { "tenant_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_tenant_id",
                schema: "crm",
                table: "crm_record_manager_grants",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_tenant_id_manager_user_id_revoked~",
                schema: "crm",
                table: "crm_record_manager_grants",
                columns: new[] { "tenant_id", "manager_user_id", "revoked_at_utc", "expires_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "lead_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "opportunity_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_account_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_lead_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "lead_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_opportunity_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "opportunity_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id",
                schema: "crm",
                table: "crm_sales_activities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_account_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "account_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_lead_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "lead_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_occurred_at_utc",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "opportunity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_tenant_id",
                schema: "crm",
                table: "crm_tenant_settings",
                column: "tenant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_tenant_id",
                schema: "crm",
                table: "crm_user_preferences",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_tenant_id_user_id",
                schema: "crm",
                table: "crm_user_preferences",
                columns: new[] { "tenant_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "crm",
                table: "idempotency_receipts",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "crm",
                table: "idempotency_receipts",
                columns: new[] { "tenant_id", "actor_key", "operation", "key_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "inbox_messages",
                column: "processed_on");

            migrationBuilder.CreateIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "outbox_messages",
                column: "processed_on");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crm_approval_decisions",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_contact_operation_correlations",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_deal_contact_roles",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_idempotency_receipts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_legacy_origins",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_opportunity_stage_history",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_person_contact_refs",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_access",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_rules",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_stages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_record_manager_grants",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_sales_activities",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_tenant_settings",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_user_preferences",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "idempotency_receipts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_transitions",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_account_contact_refs",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_leads",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_opportunities",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipelines",
                schema: "crm");
        }
    }
}
