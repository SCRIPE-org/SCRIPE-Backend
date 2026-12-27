using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "academy");

            migrationBuilder.CreateTable(
                name: "AthleteNumberSequences",
                schema: "academy",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_number = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteNumberSequences", x => x.tenant_id);
                });

            migrationBuilder.CreateTable(
                name: "Athletes",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    guardian_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primary_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    membership_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    qr_code_token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    first_name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name_en = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    first_name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name_ar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_minor = table.Column<bool>(type: "boolean", nullable: false),
                    national_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    guardian_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    guardian_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    guardian_relationship = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    emergency_contact_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    emergency_contact_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    medical_clearance_signed = table.Column<bool>(type: "boolean", nullable: false),
                    medical_notes = table.Column<string>(type: "text", nullable: true),
                    guardian_consent_signed = table.Column<bool>(type: "boolean", nullable: false),
                    intake_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_Athletes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Enrollments",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    trial_id = table.Column<Guid>(type: "uuid", nullable: true),
                    enrollment_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    catalog_price_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    price_currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    billing_status = table.Column<int>(type: "integer", nullable: false),
                    finance_invoice_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    invoiced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    settlement_mode = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    external_settlement_status = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    external_settlement_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    external_settlement_confirmed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    external_settlement_confirmed_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_age_override = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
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
                    table.PrimaryKey("PK_Enrollments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalLocations",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    contact_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    contact_phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    availability_disclaimer = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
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
                    table.PrimaryKey("PK_ExternalLocations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_receipts",
                schema: "academy",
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
                schema: "academy",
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
                name: "Offerings",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    program_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    season_id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    max_capacity = table.Column<int>(type: "integer", nullable: false),
                    min_capacity = table.Column<int>(type: "integer", nullable: false),
                    enrolled_count = table.Column<int>(type: "integer", nullable: false),
                    catalog_price_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_Offerings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "academy",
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
                name: "Programs",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    description_ar = table.Column<string>(type: "text", nullable: true),
                    min_age = table.Column<int>(type: "integer", nullable: false),
                    max_age = table.Column<int>(type: "integer", nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    gender_criteria = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_Programs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Seasons",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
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
                    table.PrimaryKey("PK_Seasons", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantSports",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enabled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    disabled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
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
                    table.PrimaryKey("PK_TenantSports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessions",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    group_name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    offering_name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    offering_name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    occurrence_date = table.Column<DateOnly>(type: "date", nullable: false),
                    objectives_en = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    objectives_ar = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    location_mode = table.Column<int>(type: "integer", nullable: false),
                    external_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location_name_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    location_name_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    partner_reservation_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    venue_reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessionSchedulingFences",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<long>(type: "bigint", nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessionSchedulingFences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Trials",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_date = table.Column<DateOnly>(type: "date", nullable: false),
                    scheduled_time = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    evaluating_coach_id = table.Column<Guid>(type: "uuid", nullable: true),
                    technical_recommendation = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    recommended_level = table.Column<int>(type: "integer", nullable: true),
                    technical_score = table.Column<int>(type: "integer", nullable: true),
                    overall_score = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    rubric_breakdown_json = table.Column<string>(type: "text", nullable: true),
                    technical_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    user_decision_notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_Trials", x => x.id);
                    table.CheckConstraint("CK_Trials_OverallScore_Range", "\"overall_score\" IS NULL OR (\"overall_score\" >= 0 AND \"overall_score\" <= 10)");
                });

            migrationBuilder.CreateTable(
                name: "TrainingGroups",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_en = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    min_capacity = table.Column<int>(type: "integer", nullable: false),
                    max_capacity = table.Column<int>(type: "integer", nullable: false),
                    active_member_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    schedule_description_en = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    schedule_description_ar = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    schedule_days_of_week = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    schedule_start_time = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    schedule_end_time = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    schedule_time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_TrainingGroups", x => x.id);
                    table.ForeignKey(
                        name: "FK_TrainingGroups_Offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "academy",
                        principalTable: "Offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceCorrections",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    before_json = table.Column<string>(type: "text", nullable: false),
                    after_json = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceCorrections", x => x.id);
                    table.ForeignKey(
                        name: "FK_AttendanceCorrections_TrainingSessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SessionAttendance",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_SessionAttendance", x => x.id);
                    table.ForeignKey(
                        name: "FK_SessionAttendance_TrainingSessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessionCoaches",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    is_substitute = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessionCoaches", x => x.id);
                    table.ForeignKey(
                        name: "FK_TrainingSessionCoaches_TrainingSessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroupCoaches",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<int>(type: "integer", nullable: false),
                    assigned_date = table.Column<DateOnly>(type: "date", nullable: false),
                    unassigned_date = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_GroupCoaches", x => x.id);
                    table.ForeignKey(
                        name: "FK_GroupCoaches_TrainingGroups_group_id",
                        column: x => x.group_id,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupMemberships",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    transfer_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    row_version = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_GroupMemberships", x => x.id);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Athletes_athlete_id",
                        column: x => x.athlete_id,
                        principalSchema: "academy",
                        principalTable: "Athletes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalSchema: "academy",
                        principalTable: "Enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_TrainingGroups_group_id",
                        column: x => x.group_id,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes",
                column: "qr_code_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_tenant_id_athlete_profile_id",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "tenant_id", "athlete_profile_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_tenant_id_contact_id",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "tenant_id", "contact_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_tenant_id_membership_number",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "tenant_id", "membership_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_tenant_id_primary_branch_id",
                schema: "academy",
                table: "Athletes",
                columns: new[] { "tenant_id", "primary_branch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_session_id",
                schema: "academy",
                table: "AttendanceCorrections",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_tenant_id_session_id_athlete_id_chang~",
                schema: "academy",
                table: "AttendanceCorrections",
                columns: new[] { "tenant_id", "session_id", "athlete_id", "changed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_tenant_id_athlete_id_offering_id",
                schema: "academy",
                table: "Enrollments",
                columns: new[] { "tenant_id", "athlete_id", "offering_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_tenant_id_billing_status",
                schema: "academy",
                table: "Enrollments",
                columns: new[] { "tenant_id", "billing_status" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_tenant_id_offering_id",
                schema: "academy",
                table: "Enrollments",
                columns: new[] { "tenant_id", "offering_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_tenant_id_payer_contact_id",
                schema: "academy",
                table: "Enrollments",
                columns: new[] { "tenant_id", "payer_contact_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_tenant_id_status",
                schema: "academy",
                table: "Enrollments",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLocations_tenant_id_branch_id",
                schema: "academy",
                table: "ExternalLocations",
                columns: new[] { "tenant_id", "branch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_group_id",
                schema: "academy",
                table: "GroupCoaches",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_tenant_id_group_id",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "tenant_id", "group_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_tenant_id_staff_member_id",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "tenant_id", "staff_member_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_athlete_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "athlete_id");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_enrollment_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_group_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_athlete_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "athlete_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_enrollment_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "enrollment_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_group_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "group_id" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_status",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "academy",
                table: "idempotency_receipts",
                column: "expires_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "academy",
                table: "idempotency_receipts",
                columns: new[] { "tenant_id", "actor_key", "operation", "key_hash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_academy_InboxMessages_ProcessedOn",
                schema: "academy",
                table: "inbox_messages",
                column: "processed_on");

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_tenant_id_branch_id",
                schema: "academy",
                table: "Offerings",
                columns: new[] { "tenant_id", "branch_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_tenant_id_program_id",
                schema: "academy",
                table: "Offerings",
                columns: new[] { "tenant_id", "program_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_tenant_id_season_id",
                schema: "academy",
                table: "Offerings",
                columns: new[] { "tenant_id", "season_id" });

            migrationBuilder.CreateIndex(
                name: "IX_academy_OutboxMessages_ProcessedOn",
                schema: "academy",
                table: "outbox_messages",
                column: "processed_on");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_tenant_id_code",
                schema: "academy",
                table: "Programs",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Programs_tenant_id_sport_id",
                schema: "academy",
                table: "Programs",
                columns: new[] { "tenant_id", "sport_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_tenant_id_start_date_end_date",
                schema: "academy",
                table: "Seasons",
                columns: new[] { "tenant_id", "start_date", "end_date" });

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_session_id",
                schema: "academy",
                table: "SessionAttendance",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_tenant_id_session_id_athlete_id",
                schema: "academy",
                table: "SessionAttendance",
                columns: new[] { "tenant_id", "session_id", "athlete_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_tenant_id_is_active",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "tenant_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_tenant_id_sport_id",
                schema: "academy",
                table: "TenantSports",
                columns: new[] { "tenant_id", "sport_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_offering_id",
                schema: "academy",
                table: "TrainingGroups",
                column: "offering_id");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_tenant_id_offering_id",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "tenant_id", "offering_id" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_tenant_id_status",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_session_id",
                schema: "academy",
                table: "TrainingSessionCoaches",
                column: "session_id");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_tenant_id_session_id",
                schema: "academy",
                table: "TrainingSessionCoaches",
                columns: new[] { "tenant_id", "session_id" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_tenant_id_staff_member_id_session_id",
                schema: "academy",
                table: "TrainingSessionCoaches",
                columns: new[] { "tenant_id", "staff_member_id", "session_id" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_tenant_id_branch_id_start_utc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "tenant_id", "branch_id", "start_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_tenant_id_group_id_start_utc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "tenant_id", "group_id", "start_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_tenant_id_start_utc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "tenant_id", "start_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_tenant_id_athlete_id",
                schema: "academy",
                table: "Trials",
                columns: new[] { "tenant_id", "athlete_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_tenant_id_offering_id",
                schema: "academy",
                table: "Trials",
                columns: new[] { "tenant_id", "offering_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_tenant_id_status",
                schema: "academy",
                table: "Trials",
                columns: new[] { "tenant_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AthleteNumberSequences",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "AttendanceCorrections",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "ExternalLocations",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "GroupCoaches",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "GroupMemberships",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "idempotency_receipts",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Programs",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Seasons",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "SessionAttendance",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "TenantSports",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "TrainingSessionCoaches",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "TrainingSessionSchedulingFences",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Trials",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Athletes",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Enrollments",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "TrainingGroups",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "TrainingSessions",
                schema: "academy");

            migrationBuilder.DropTable(
                name: "Offerings",
                schema: "academy");
        }
    }
}
