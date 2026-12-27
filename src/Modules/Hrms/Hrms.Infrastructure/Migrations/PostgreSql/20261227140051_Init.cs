using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "hrms");

            migrationBuilder.CreateTable(
                name: "candidates",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    full_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    applied_job_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    intended_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    intended_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    application_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    decision_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    converted_staff_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    converted_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "certifications",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    issuer = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    issued_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_certifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "employment_contracts",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contract_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    contract_type = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    signed_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    job_title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    legal_employer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    working_hours_per_week = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    notice_period_days = table.Column<int>(type: "integer", nullable: true),
                    base_salary = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    document_media_id = table.Column<Guid>(type: "uuid", nullable: true),
                    document_file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    previous_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amendment_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employment_contracts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "employment_lifecycle_changes",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    change_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    effective_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    previous_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    new_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    previous_home_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_home_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_primary_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_primary_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_direct_manager_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_direct_manager_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    new_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_employment_lifecycle_changes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "employment_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    employment_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_employment_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_receipts",
                schema: "hrms",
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
                schema: "hrms",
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
                name: "job_definitions",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_job_definitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "job_grades",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_job_grades", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "leave_balance_movements",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    leave_balance_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_type = table.Column<int>(type: "integer", nullable: false),
                    amount_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    balance_after = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reference_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_leave_balance_movements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "leave_balances",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    leave_year = table.Column<int>(type: "integer", nullable: false),
                    entitled_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    opening_balance_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    carried_over_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    adjusted_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    used_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    prior_service_years = table.Column<int>(type: "integer", nullable: false),
                    has_verified_disability = table.Column<bool>(type: "boolean", nullable: false),
                    is_hazardous_location = table.Column<bool>(type: "boolean", nullable: false),
                    company_policy_days_override = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    entitlement_rule_applied = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    requires_review = table.Column<bool>(type: "boolean", nullable: false),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_balances", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "leave_requests",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    leave_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    total_days = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    attachment_media_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    attachment_file_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    decision_by_user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    decision_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    decision_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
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
                    table.PrimaryKey("PK_leave_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "leave_types",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    category = table.Column<int>(type: "integer", nullable: false),
                    deducts_from_annual_balance = table.Column<bool>(type: "boolean", nullable: false),
                    max_consecutive_days = table.Column<int>(type: "integer", nullable: true),
                    max_days_per_year = table.Column<int>(type: "integer", nullable: true),
                    requires_attachment = table.Column<bool>(type: "boolean", nullable: false),
                    is_paid = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_leave_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "hrms",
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
                name: "payroll_periods",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    year = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<int>(type: "integer", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_payroll_periods", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "public_holidays",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_public_holidays", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "qualifications",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    institution = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    awarded_on = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_qualifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shift_templates",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    start_time = table.Column<TimeSpan>(type: "interval", nullable: false),
                    end_time = table.Column<TimeSpan>(type: "interval", nullable: false),
                    is_overnight = table.Column<bool>(type: "boolean", nullable: false),
                    break_minutes = table.Column<int>(type: "integer", nullable: false),
                    duration_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    grace_late_minutes = table.Column<int>(type: "integer", nullable: false),
                    grace_early_departure_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_shift_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    organization_unit_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    assignment_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    valid_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    valid_to = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_staff_assignments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_availabilities",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    day_of_week = table.Column<int>(type: "integer", nullable: false),
                    start_time = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    end_time = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    is_available = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_staff_availabilities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_competencies",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    competency_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    level = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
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
                    table.PrimaryKey("PK_staff_competencies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_documents",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    document_media_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    file_size = table.Column<long>(type: "bigint", nullable: true),
                    mime_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    issue_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expiry_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_confidential = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_documents", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_members",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    identity_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    full_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    first_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    last_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    job_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    employee_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    hire_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    home_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primary_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    additional_department_ids = table.Column<string>(type: "text", nullable: false),
                    job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_manager_id = table.Column<Guid>(type: "uuid", nullable: true),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    termination_reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    termination_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    probation_start_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    probation_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    probation_outcome = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    probation_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_staff_members", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "staff_personal_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date_of_birth = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    nationality = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    marital_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    military_status = table.Column<int>(type: "integer", nullable: false),
                    national_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    social_insurance_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    tax_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    emergency_contact_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    emergency_contact_relationship = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    emergency_contact_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    dependents_count = table.Column<int>(type: "integer", nullable: false),
                    bank_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    bank_account_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    iban = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    swift_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    medical_fitness_status = table.Column<int>(type: "integer", nullable: false),
                    medical_certificate_expiry_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    medical_restrictions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_personal_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "work_schedules",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    weekly_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    grace_late_minutes = table.Column<int>(type: "integer", nullable: false),
                    grace_early_departure_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_work_schedules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "candidate_activities",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    previous_status = table.Column<int>(type: "integer", nullable: true),
                    new_status = table.Column<int>(type: "integer", nullable: true),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    details = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    performed_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    occurred_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidate_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_activities_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "candidate_documents",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    document_media_id = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    file_size = table.Column<long>(type: "bigint", nullable: true),
                    mime_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidate_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_documents_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "candidate_interviews",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round_number = table.Column<int>(type: "integer", nullable: false),
                    interview_type = table.Column<int>(type: "integer", nullable: false),
                    scheduled_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    scheduled_end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    interviewer_staff_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    interviewer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    location_or_link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: true),
                    recommendation = table.Column<int>(type: "integer", nullable: false),
                    evaluation_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    rescheduled_from_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reschedule_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidate_interviews", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_interviews_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payroll_runs",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_period_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    run_date = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    total_gross_earnings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_net_payable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total_employees_count = table.Column<int>(type: "integer", nullable: false),
                    needs_review_count = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    finalized_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finalized_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    payment_status = table.Column<int>(type: "integer", nullable: false),
                    payment_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    payment_method = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    payment_reported_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payment_reported_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_payroll_runs", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_runs_payroll_periods_payroll_period_id",
                        column: x => x.payroll_period_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_periods",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "compensation_components",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<int>(type: "integer", nullable: false),
                    frequency = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    is_taxable = table.Column<bool>(type: "boolean", nullable: false),
                    is_subject_to_social_insurance = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_compensation_components", x => x.id);
                    table.ForeignKey(
                        name: "FK_compensation_components_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "compensation_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    wage_basis = table.Column<int>(type: "integer", nullable: false),
                    base_rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    source_contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                    change_reason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compensation_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_compensation_records_employment_contracts_source_contract_id",
                        column: x => x.source_contract_id,
                        principalSchema: "hrms",
                        principalTable: "employment_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_compensation_records_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_shift_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    custom_start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    custom_end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_shift_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_staff_shift_assignments_shift_templates_shift_template_id",
                        column: x => x.shift_template_id,
                        principalSchema: "hrms",
                        principalTable: "shift_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_staff_shift_assignments_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attendance_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    check_in_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    check_out_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    total_worked_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    work_schedule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    shift_template_id = table.Column<Guid>(type: "uuid", nullable: true),
                    timezone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    external_row_key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    is_manually_corrected = table.Column<bool>(type: "boolean", nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    late_minutes = table.Column<int>(type: "integer", nullable: false),
                    early_departure_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_late_within_grace = table.Column<bool>(type: "boolean", nullable: false),
                    is_late_exceeding_grace = table.Column<bool>(type: "boolean", nullable: false),
                    is_early_departure_within_grace = table.Column<bool>(type: "boolean", nullable: false),
                    is_early_departure_exceeding_grace = table.Column<bool>(type: "boolean", nullable: false),
                    recorded_overtime_minutes = table.Column<int>(type: "integer", nullable: false),
                    approved_overtime_minutes = table.Column<int>(type: "integer", nullable: false),
                    is_overtime_approved = table.Column<bool>(type: "boolean", nullable: false),
                    overtime_approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    overtime_approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    overtime_approval_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_confirmed_absence = table.Column<bool>(type: "boolean", nullable: false),
                    confirmed_absence_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    confirmed_absence_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    confirmed_absence_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    leave_request_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_attendance_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_attendance_records_leave_requests_leave_request_id",
                        column: x => x.leave_request_id,
                        principalSchema: "hrms",
                        principalTable: "leave_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_attendance_records_shift_templates_shift_template_id",
                        column: x => x.shift_template_id,
                        principalSchema: "hrms",
                        principalTable: "shift_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_attendance_records_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attendance_records_work_schedules_work_schedule_id",
                        column: x => x.work_schedule_id,
                        principalSchema: "hrms",
                        principalTable: "work_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "staff_schedule_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_schedule_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_staff_schedule_assignments_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_staff_schedule_assignments_work_schedules_work_schedule_id",
                        column: x => x.work_schedule_id,
                        principalSchema: "hrms",
                        principalTable: "work_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_schedule_days",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    work_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day_of_week = table.Column<int>(type: "integer", nullable: false),
                    is_working_day = table.Column<bool>(type: "boolean", nullable: false),
                    start_time = table.Column<TimeSpan>(type: "interval", nullable: true),
                    end_time = table.Column<TimeSpan>(type: "interval", nullable: true),
                    break_minutes = table.Column<int>(type: "integer", nullable: false),
                    expected_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_work_schedule_days", x => x.id);
                    table.ForeignKey(
                        name: "FK_work_schedule_days_work_schedules_work_schedule_id",
                        column: x => x.work_schedule_id,
                        principalSchema: "hrms",
                        principalTable: "work_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payroll_employee_results",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    wage_basis = table.Column<int>(type: "integer", nullable: false),
                    base_rate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    base_earnings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    recurring_allowances = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    one_off_earnings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    approved_overtime_earnings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    recorded_deductions = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    gross_earnings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    employee_statutory_withholdings = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    employer_statutory_contributions = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    net_payable = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    requires_review = table.Column<bool>(type: "boolean", nullable: false),
                    review_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_payroll_employee_results", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_employee_results_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_payroll_employee_results_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attendance_record_corrections",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    attendance_record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_check_in_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    previous_check_out_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    new_check_in_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    new_check_out_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    previous_worked_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    new_worked_hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    corrected_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    corrected_by_user_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_attendance_record_corrections", x => x.id);
                    table.ForeignKey(
                        name: "FK_attendance_record_corrections_attendance_records_attendance~",
                        column: x => x.attendance_record_id,
                        principalSchema: "hrms",
                        principalTable: "attendance_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payroll_line_items",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payroll_employee_result_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_type = table.Column<int>(type: "integer", nullable: false),
                    source_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    calculation_details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_pending_review = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_payroll_line_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_payroll_line_items_payroll_employee_results_payroll_employe~",
                        column: x => x.payroll_employee_result_id,
                        principalSchema: "hrms",
                        principalTable: "payroll_employee_results",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_record_corrections_attendance_record_id",
                schema: "hrms",
                table: "attendance_record_corrections",
                column: "attendance_record_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_record_corrections_tenant_id",
                schema: "hrms",
                table: "attendance_record_corrections",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_leave_request_id",
                schema: "hrms",
                table: "attendance_records",
                column: "leave_request_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_shift_template_id",
                schema: "hrms",
                table: "attendance_records",
                column: "shift_template_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_staff_member_id",
                schema: "hrms",
                table: "attendance_records",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id",
                schema: "hrms",
                table: "attendance_records",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_date",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "date" });

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_staff_member_id_date",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "staff_member_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_work_schedule_id",
                schema: "hrms",
                table: "attendance_records",
                column: "work_schedule_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_candidate_id",
                schema: "hrms",
                table: "candidate_activities",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_tenant_id",
                schema: "hrms",
                table: "candidate_activities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_tenant_id_candidate_id_occurred_at_utc",
                schema: "hrms",
                table: "candidate_activities",
                columns: new[] { "tenant_id", "candidate_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_candidate_id",
                schema: "hrms",
                table: "candidate_documents",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_tenant_id",
                schema: "hrms",
                table: "candidate_documents",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_tenant_id_candidate_id_document_type",
                schema: "hrms",
                table: "candidate_documents",
                columns: new[] { "tenant_id", "candidate_id", "document_type" });

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_candidate_id",
                schema: "hrms",
                table: "candidate_interviews",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id",
                schema: "hrms",
                table: "candidate_interviews",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id_candidate_id_round_number",
                schema: "hrms",
                table: "candidate_interviews",
                columns: new[] { "tenant_id", "candidate_id", "round_number" });

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id_status",
                schema: "hrms",
                table: "candidate_interviews",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id",
                schema: "hrms",
                table: "candidates",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_candidate_code",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "candidate_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_converted_staff_member_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "converted_staff_member_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_intended_branch_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "intended_branch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_intended_department_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "intended_department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_status",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_certifications_tenant_id",
                schema: "hrms",
                table: "certifications",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_staff_member_id",
                schema: "hrms",
                table: "compensation_components",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id",
                schema: "hrms",
                table: "compensation_components",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_category",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "category" });

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_effective~",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "IX_compensation_components_tenant_id_staff_member_id_status",
                schema: "hrms",
                table: "compensation_components",
                columns: new[] { "tenant_id", "staff_member_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_source_contract_id",
                schema: "hrms",
                table: "compensation_records",
                column: "source_contract_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_staff_member_id",
                schema: "hrms",
                table: "compensation_records",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id",
                schema: "hrms",
                table: "compensation_records",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id_staff_member_id_effective_fr~",
                schema: "hrms",
                table: "compensation_records",
                columns: new[] { "tenant_id", "staff_member_id", "effective_from" });

            migrationBuilder.CreateIndex(
                name: "IX_compensation_records_tenant_id_staff_member_id_is_active",
                schema: "hrms",
                table: "compensation_records",
                columns: new[] { "tenant_id", "staff_member_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_staff_member_id",
                schema: "hrms",
                table: "employment_contracts",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id",
                schema: "hrms",
                table: "employment_contracts",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_contract_number",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "contract_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_end_date",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "end_date" });

            migrationBuilder.CreateIndex(
                name: "IX_employment_contracts_tenant_id_staff_member_id_is_active",
                schema: "hrms",
                table: "employment_contracts",
                columns: new[] { "tenant_id", "staff_member_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_staff_member_id",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_tenant_id",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_employment_lifecycle_changes_tenant_id_staff_member_id_effe~",
                schema: "hrms",
                table: "employment_lifecycle_changes",
                columns: new[] { "tenant_id", "staff_member_id", "effective_date" });

            migrationBuilder.CreateIndex(
                name: "IX_employment_records_tenant_id",
                schema: "hrms",
                table: "employment_records",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "hrms",
                table: "idempotency_receipts",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "hrms",
                table: "idempotency_receipts",
                columns: new[] { "tenant_id", "actor_key", "operation", "key_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hrms_InboxMessages_ProcessedOn",
                schema: "hrms",
                table: "inbox_messages",
                column: "processed_on");

            migrationBuilder.CreateIndex(
                name: "IX_job_definitions_tenant_id",
                schema: "hrms",
                table: "job_definitions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_job_definitions_tenant_id_code",
                schema: "hrms",
                table: "job_definitions",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_job_grades_tenant_id",
                schema: "hrms",
                table: "job_grades",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_job_grades_tenant_id_code",
                schema: "hrms",
                table: "job_grades",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_leave_balance_id",
                schema: "hrms",
                table: "leave_balance_movements",
                column: "leave_balance_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id",
                schema: "hrms",
                table: "leave_balance_movements",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true,
                filter: "\"idempotency_key\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_staff_member_id",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_leave_balances_tenant_id",
                schema: "hrms",
                table: "leave_balances",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_balances_tenant_id_staff_member_id_leave_year",
                schema: "hrms",
                table: "leave_balances",
                columns: new[] { "tenant_id", "staff_member_id", "leave_year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_tenant_id",
                schema: "hrms",
                table: "leave_requests",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_tenant_id_staff_member_id_start_date_end_date",
                schema: "hrms",
                table: "leave_requests",
                columns: new[] { "tenant_id", "staff_member_id", "start_date", "end_date" });

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_tenant_id_staff_member_id_status",
                schema: "hrms",
                table: "leave_requests",
                columns: new[] { "tenant_id", "staff_member_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_tenant_id",
                schema: "hrms",
                table: "leave_types",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_tenant_id_code",
                schema: "hrms",
                table: "leave_types",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hrms_OutboxMessages_ProcessedOn",
                schema: "hrms",
                table: "outbox_messages",
                column: "processed_on");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_payroll_run_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_staff_member_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_tenant_id",
                schema: "hrms",
                table: "payroll_employee_results",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_employee_results_tenant_id_payroll_run_id_staff_mem~",
                schema: "hrms",
                table: "payroll_employee_results",
                columns: new[] { "tenant_id", "payroll_run_id", "staff_member_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_payroll_employee_result_id",
                schema: "hrms",
                table: "payroll_line_items",
                column: "payroll_employee_result_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_tenant_id",
                schema: "hrms",
                table: "payroll_line_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_line_items_tenant_id_payroll_employee_result_id_lin~",
                schema: "hrms",
                table: "payroll_line_items",
                columns: new[] { "tenant_id", "payroll_employee_result_id", "line_type" });

            migrationBuilder.CreateIndex(
                name: "IX_payroll_periods_tenant_id",
                schema: "hrms",
                table: "payroll_periods",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_periods_tenant_id_year_month",
                schema: "hrms",
                table: "payroll_periods",
                columns: new[] { "tenant_id", "year", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_payroll_period_id",
                schema: "hrms",
                table: "payroll_runs",
                column: "payroll_period_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id",
                schema: "hrms",
                table: "payroll_runs",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id_run_number",
                schema: "hrms",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "run_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payroll_runs_tenant_id_status",
                schema: "hrms",
                table: "payroll_runs",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_public_holidays_tenant_id",
                schema: "hrms",
                table: "public_holidays",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_public_holidays_tenant_id_date_branch_id",
                schema: "hrms",
                table: "public_holidays",
                columns: new[] { "tenant_id", "date", "branch_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_qualifications_tenant_id",
                schema: "hrms",
                table: "qualifications",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_shift_templates_tenant_id",
                schema: "hrms",
                table: "shift_templates",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_shift_templates_tenant_id_code",
                schema: "hrms",
                table: "shift_templates",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_assignments_tenant_id",
                schema: "hrms",
                table: "staff_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_availabilities_tenant_id",
                schema: "hrms",
                table: "staff_availabilities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_competencies_tenant_id",
                schema: "hrms",
                table: "staff_competencies",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_documents_staff_member_id",
                schema: "hrms",
                table: "staff_documents",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_documents_tenant_id",
                schema: "hrms",
                table: "staff_documents",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_documents_tenant_id_expiry_date",
                schema: "hrms",
                table: "staff_documents",
                columns: new[] { "tenant_id", "expiry_date" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_documents_tenant_id_staff_member_id_document_type",
                schema: "hrms",
                table: "staff_documents",
                columns: new[] { "tenant_id", "staff_member_id", "document_type" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_direct_manager_id",
                schema: "hrms",
                table: "staff_members",
                column: "direct_manager_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_home_branch_id",
                schema: "hrms",
                table: "staff_members",
                column: "home_branch_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_primary_department_id",
                schema: "hrms",
                table: "staff_members",
                column: "primary_department_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_tenant_id",
                schema: "hrms",
                table: "staff_members",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_members_tenant_id_employee_code",
                schema: "hrms",
                table: "staff_members",
                columns: new[] { "tenant_id", "employee_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_personal_records_tenant_id",
                schema: "hrms",
                table: "staff_personal_records",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_personal_records_tenant_id_national_id",
                schema: "hrms",
                table: "staff_personal_records",
                columns: new[] { "tenant_id", "national_id" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_personal_records_tenant_id_staff_member_id",
                schema: "hrms",
                table: "staff_personal_records",
                columns: new[] { "tenant_id", "staff_member_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_staff_member_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id_staff_member_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id_staff_member_id_effect~",
                schema: "hrms",
                table: "staff_schedule_assignments",
                columns: new[] { "tenant_id", "staff_member_id", "effective_start_date" });

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_work_schedule_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "work_schedule_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_shift_template_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "shift_template_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_staff_member_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "staff_member_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_tenant_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_tenant_id_staff_member_id_date",
                schema: "hrms",
                table: "staff_shift_assignments",
                columns: new[] { "tenant_id", "staff_member_id", "date" });

            migrationBuilder.CreateIndex(
                name: "IX_work_schedule_days_tenant_id",
                schema: "hrms",
                table: "work_schedule_days",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_schedule_days_tenant_id_work_schedule_id_day_of_week",
                schema: "hrms",
                table: "work_schedule_days",
                columns: new[] { "tenant_id", "work_schedule_id", "day_of_week" });

            migrationBuilder.CreateIndex(
                name: "IX_work_schedule_days_work_schedule_id",
                schema: "hrms",
                table: "work_schedule_days",
                column: "work_schedule_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_schedules_tenant_id",
                schema: "hrms",
                table: "work_schedules",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_schedules_tenant_id_code",
                schema: "hrms",
                table: "work_schedules",
                columns: new[] { "tenant_id", "code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendance_record_corrections",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "candidate_activities",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "candidate_documents",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "candidate_interviews",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "certifications",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "compensation_components",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "compensation_records",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employment_lifecycle_changes",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employment_records",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "idempotency_receipts",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "job_definitions",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "job_grades",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "leave_balance_movements",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "leave_balances",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "leave_types",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_line_items",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "public_holidays",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "qualifications",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_assignments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_availabilities",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_competencies",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_documents",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_personal_records",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_schedule_assignments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_shift_assignments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "work_schedule_days",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "attendance_records",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "candidates",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employment_contracts",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_employee_results",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "leave_requests",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "shift_templates",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "work_schedules",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_runs",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "staff_members",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_periods",
                schema: "hrms");
        }
    }
}
