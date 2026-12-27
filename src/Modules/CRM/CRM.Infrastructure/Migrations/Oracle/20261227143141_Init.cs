using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "CRM");

            migrationBuilder.CreateTable(
                name: "crm_account_contact_refs",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CANONICAL_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTACT_TYPE_SNAPSHOT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMMERCIAL_TIER_CODE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    PREFERRED_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: true),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMERCIAL_NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_account_contact_refs", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_approval_decisions",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TRANSITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FROM_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    TO_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    ROLE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    APPROVER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 1),
                    AMOUNT_SNAPSHOT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    DECISION_NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    DECIDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_contact_operation_correlations",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CRM_ENTITY_TYPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    CRM_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CANONICAL_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CORRELATION_KIND = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    CORRELATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_contact_operation_correlations", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CANONICAL_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAKEHOLDER_ROLE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false, defaultValue: "DecisionMaker"),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPERATION_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    IDEMPOTENCY_KEY_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    PAYLOAD_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS_CODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESPONSE_PAYLOAD_JSON = table.Column<string>(type: "CLOB", maxLength: 64000, nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REPLAY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_REPLAYED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    FIRST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    LAST_NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    CONTACT_NAME = table.Column<string>(type: "CLOB", nullable: true),
                    COMPANY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    SUBMISSION_COMPANY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    SUBMISSION_CONTACT_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(254)", maxLength: 254, nullable: true),
                    SUBMISSION_EMAIL = table.Column<string>(type: "VARCHAR2(254)", maxLength: 254, nullable: true),
                    PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SUBMISSION_PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    SUBMISSION_MESSAGE = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SOURCE_CODE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    SOURCE_REFERENCE = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
                    ESTIMATED_VALUE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false, defaultValue: "SAR"),
                    DISQUALIFICATION_REASON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    DISQUALIFICATION_REASON_CODE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    QUALIFICATION_NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    QUALIFIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    QUALIFIED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISQUALIFIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    QUALIFICATION_DECISION = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ORGANIZATION_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERSON_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VERIFIED_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    ENTERED_STAGE_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_leads", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGACY_TABLE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    LEGACY_ID = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    CRM_ENTITY_TYPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    CRM_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MIGRATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(240)", maxLength: 240, nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANONICAL_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    PIPELINE_VERSION_SNAPSHOT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_ACTIVE_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEAL_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HQ_OUTCOME_KIND = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TARGET_EXISTING_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ESTIMATED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false, defaultValue: "SAR"),
                    TARGET_CLOSE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOSS_REASON_CODE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    COMPETITOR_NAME = table.Column<string>(type: "VARCHAR2(160)", maxLength: 160, nullable: true),
                    CLOSE_NOTES = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    APPROVAL_EVIDENCE_REF = table.Column<string>(type: "VARCHAR2(512)", maxLength: 512, nullable: true),
                    CLOSED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CLOSED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DIRECT_CREATE_SOURCE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    DIRECT_CREATE_RATIONALE = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    EXIT_CHECKLIST_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    PRIMARY_CONTACT_ROLE = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    SOLUTION_FIT_CONFIRMED = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunities", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_opportunity_stage_history",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FROM_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    TO_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    FROM_STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    FROM_STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    TO_STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    TO_STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRANSITION_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USED_STAGE_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ACTOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_person_contact_refs",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERSON_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIMARY_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOB_TITLE_SNAPSHOT = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    DEPARTMENT_NAME = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMERCIAL_NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_person_contact_refs", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRINCIPAL_KIND = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    PRINCIPAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACCESS_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 1),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 1),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    ENTITY_TYPE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "deal"),
                    IS_DEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
                    ACCESS_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    PROPERTIES_JSON = table.Column<string>(type: "CLOB", maxLength: 16000, nullable: true),
                    TRANSITIONS_JSON = table.Column<string>(type: "CLOB", maxLength: 64000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipelines", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_record_manager_grants",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MANAGER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCOPE_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TARGET_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TARGET_OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TARGET_ENTITY_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TARGET_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BASE_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    DEFAULT_DEAL_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    AUTO_CONVERT_AMOUNTS_TO_BASE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SHOW_DUAL_CURRENCY_BADGES = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOW_USER_CURRENCY_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SNAPSHOT_EXCHANGE_RATE_ON_DEAL_CREATION = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STAGE_GATE_STRICTNESS = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    REQUIRE_VERIFIED_CONTACT_ON_PROPOSAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REQUIRE_CLOSE_NOTES_ON_WIN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DEFAULT_LEAD_SOURCE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    SLA_LEAD_RESPONSE_HOURS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STALLED_DEAL_THRESHOLD_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DUPLICATE_DETECTION_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    LEAD_AUTO_ASSIGNMENT_RULE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    ENABLE_CATALOG_PRICING_QUOTE_HANDOFF = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENABLE_VENUE_ACADEMY_COMMERCIAL_HANDOFF = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    AUTO_CREATE_WORK_ITEMS_ON_STAGE_MOVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DEFAULT_COMMUNICATION_CHANNEL = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    AUTO_SYNC_CONTACTS_ON_CONVERT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CUSTOM_FIELDS_CONFIG_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    DEFAULT_DEAL_VIEW_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    DEFAULT_PIPELINE_CODE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CARD_DENSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    LEAD_VISIBILITY_DEFAULT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    OPPORTUNITY_VISIBILITY_DEFAULT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    ACCOUNT_VISIBILITY_DEFAULT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    CONTACT_VISIBILITY_DEFAULT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    ACTIVITY_VISIBILITY_DEFAULT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    DEFAULT_INBOUND_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OVERRIDE_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    DEFAULT_DEAL_VIEW_MODE = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    DEFAULT_PIPELINE_CODE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CARD_DENSITY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    AUTO_CONVERT_AMOUNTS_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    SHOW_DUAL_CURRENCY_BADGES_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    DAILY_DIGEST_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STAGE_MOVE_NOTIFICATIONS_ENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_user_preferences", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    OPERATION = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "CRM",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANONICAL_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTIVITY_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUMMARY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    BODY_TEXT = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    METADATA_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    WORK_ITEM_REF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMUNICATION_REF_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTAINS_PII = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ACTOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTOR_DISPLAY_SNAPSHOT = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_contact_refs_ACCOUNT_ID",
                        column: x => x.ACCOUNT_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_account_contact_refs",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_leads",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_OPPORTUNITY_ID",
                        column: x => x.OPPORTUNITY_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_opportunities",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_stages",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LABEL_EN = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    LABEL_AR = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    PROBABILITY_PERCENT = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    REQUIRED_EXIT_FIELDS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    STATUS_CATEGORY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "in_progress"),
                    SLA_TARGET_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CANVAS_X = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CANVAS_Y = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PROPERTIES_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    MIGRATED_TO_STAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TRIGGER_DEAL_CONVERSION = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_stages", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_stages_crm_pipelines_PIPELINE_ID",
                        column: x => x.PIPELINE_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_pipelines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: true),
                    FROM_STAGE_KEYS_JSON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    TO_STAGE_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    DIRECTION = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false, defaultValue: "forward"),
                    SOURCE_PORT = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: true),
                    TARGET_PORT = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: true),
                    DOMAIN_EVENT_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false, defaultValue: "GenericEvent"),
                    TRIGGERS_JSON = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PROPERTIES_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_transitions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_transitions_crm_pipelines_PIPELINE_ID",
                        column: x => x.PIPELINE_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_pipelines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TRANSITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: false),
                    RULE_TYPE_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TITLE_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TITLE_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    CONFIGURATION_JSON = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_rules", x => x.ID);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_rules_crm_pipeline_transitions_TRANSITION_ID",
                        column: x => x.TRANSITION_ID,
                        principalSchema: "CRM",
                        principalTable: "crm_pipeline_transitions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TENANT_ID",
                schema: "CRM",
                table: "crm_account_contact_refs",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TENANT_ID_CANONICAL_CONTACT_ID",
                schema: "CRM",
                table: "crm_account_contact_refs",
                columns: new[] { "TENANT_ID", "CANONICAL_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TENANT_ID_OWNER_TEAM_ID",
                schema: "CRM",
                table: "crm_account_contact_refs",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TENANT_ID_OWNER_USER_ID",
                schema: "CRM",
                table: "crm_account_contact_refs",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TENANT_ID_OPPORTUNITY_ID",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TENANT_ID_OPPORTUNITY_ID_TO_STAGE_KEY_STATUS",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "TO_STAGE_KEY", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "FROM_STAGE_KEY", "TO_STAGE_KEY", "DECIDED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TENANT_ID",
                schema: "CRM",
                table: "crm_contact_operation_correlations",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TENANT_ID_CANONICAL_CONTACT_ID",
                schema: "CRM",
                table: "crm_contact_operation_correlations",
                columns: new[] { "TENANT_ID", "CANONICAL_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TENANT_ID_CRM_ENTITY_TYPE_CRM_ENTITY_ID",
                schema: "CRM",
                table: "crm_contact_operation_correlations",
                columns: new[] { "TENANT_ID", "CRM_ENTITY_TYPE", "CRM_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID",
                schema: "CRM",
                table: "crm_deal_contact_roles",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID_OPPORTUNITY_ID_CANONICAL_CONTACT_ID",
                schema: "CRM",
                table: "crm_deal_contact_roles",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "CANONICAL_CONTACT_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TENANT_ID_OPPORTUNITY_ID_STAKEHOLDER_ROLE",
                schema: "CRM",
                table: "crm_deal_contact_roles",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "STAKEHOLDER_ROLE" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TENANT_ID",
                schema: "CRM",
                table: "crm_idempotency_receipts",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TENANT_ID_OPERATION_KEY_IDEMPOTENCY_KEY_HASH",
                schema: "CRM",
                table: "crm_idempotency_receipts",
                columns: new[] { "TENANT_ID", "OPERATION_KEY", "IDEMPOTENCY_KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID", "STAGE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "STATUS", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID",
                schema: "CRM",
                table: "crm_leads",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_CONVERTED_ACCOUNT_ID",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "CONVERTED_ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_CREATED_AT",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "CREATED_AT" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_EMAIL",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "EMAIL" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_ORGANIZATION_CONTACT_ID",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "ORGANIZATION_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_OWNER_TEAM_ID",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_OWNER_USER_ID",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_PERSON_CONTACT_ID",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "PERSON_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_PIPELINE_ID_STAGE_KEY",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "STAGE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_STATUS",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TENANT_ID",
                schema: "CRM",
                table: "crm_legacy_origins",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TENANT_ID_LEGACY_TABLE_LEGACY_ID",
                schema: "CRM",
                table: "crm_legacy_origins",
                columns: new[] { "TENANT_ID", "LEGACY_TABLE", "LEGACY_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "OWNER_USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "STAGE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID",
                schema: "CRM",
                table: "crm_opportunities",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_ACCOUNT_ID",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_CANONICAL_CONTACT_ID",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "CANONICAL_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_CURRENCY_CODE_STATUS",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "CURRENCY_CODE", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_LEAD_ID",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "LEAD_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_OWNER_TEAM_ID",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_OWNER_USER_ID",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_STATUS_STAGE_KEY",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "STATUS", "STAGE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID",
                schema: "CRM",
                table: "crm_opportunity_stage_history",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID_OCCURRED_AT_UTC",
                schema: "CRM",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TENANT_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID_OPPORTUNITY_ID",
                schema: "CRM",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TENANT_ID",
                schema: "CRM",
                table: "crm_person_contact_refs",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TENANT_ID_OWNER_TEAM_ID",
                schema: "CRM",
                table: "crm_person_contact_refs",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TENANT_ID_OWNER_USER_ID",
                schema: "CRM",
                table: "crm_person_contact_refs",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TENANT_ID_PERSON_CONTACT_ID",
                schema: "CRM",
                table: "crm_person_contact_refs",
                columns: new[] { "TENANT_ID", "PERSON_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TENANT_ID_PRIMARY_ACCOUNT_ID",
                schema: "CRM",
                table: "crm_person_contact_refs",
                columns: new[] { "TENANT_ID", "PRIMARY_ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TENANT_ID_PIPELINE_ID",
                schema: "CRM",
                table: "crm_pipeline_access",
                columns: new[] { "TENANT_ID", "PIPELINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TENANT_ID_PRINCIPAL_KIND_PRINCIPAL_ID_PIPELINE_ID",
                schema: "CRM",
                table: "crm_pipeline_access",
                columns: new[] { "TENANT_ID", "PRINCIPAL_KIND", "PRINCIPAL_ID", "PIPELINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TENANT_ID",
                schema: "CRM",
                table: "crm_pipeline_rules",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TRANSITION_ID_CATEGORY_SORT_ORDER",
                schema: "CRM",
                table: "crm_pipeline_rules",
                columns: new[] { "TRANSITION_ID", "CATEGORY", "SORT_ORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PIPELINE_ID_SORT_ORDER",
                schema: "CRM",
                table: "crm_pipeline_stages",
                columns: new[] { "PIPELINE_ID", "SORT_ORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PIPELINE_ID_STAGE_KEY",
                schema: "CRM",
                table: "crm_pipeline_stages",
                columns: new[] { "PIPELINE_ID", "STAGE_KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_TENANT_ID",
                schema: "CRM",
                table: "crm_pipeline_stages",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_PIPELINE_ID_TO_STAGE_KEY",
                schema: "CRM",
                table: "crm_pipeline_transitions",
                columns: new[] { "PIPELINE_ID", "TO_STAGE_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_TENANT_ID",
                schema: "CRM",
                table: "crm_pipeline_transitions",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TENANT_ID",
                schema: "CRM",
                table: "crm_pipelines",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TENANT_ID_KEY",
                schema: "CRM",
                table: "crm_pipelines",
                columns: new[] { "TENANT_ID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TENANT_ID",
                schema: "CRM",
                table: "crm_record_manager_grants",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TENANT_ID_MANAGER_USER_ID_REVOKED_AT_UTC_EXPIRES_AT_UTC",
                schema: "CRM",
                table: "crm_record_manager_grants",
                columns: new[] { "TENANT_ID", "MANAGER_USER_ID", "REVOKED_AT_UTC", "EXPIRES_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "LEAD_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_ACCOUNT_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                column: "ACCOUNT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_LEAD_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                column: "LEAD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_OPPORTUNITY_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                column: "OPPORTUNITY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_ACCOUNT_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "ACCOUNT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_LEAD_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "LEAD_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_OCCURRED_AT_UTC",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TENANT_ID_OPPORTUNITY_ID",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_TENANT_ID",
                schema: "CRM",
                table: "crm_tenant_settings",
                column: "TENANT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TENANT_ID",
                schema: "CRM",
                table: "crm_user_preferences",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TENANT_ID_USER_ID",
                schema: "CRM",
                table: "crm_user_preferences",
                columns: new[] { "TENANT_ID", "USER_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "CRM",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "CRM",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_InboxMessages_ProcessedOn",
                schema: "CRM",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OutboxMessages_ProcessedOn",
                schema: "CRM",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crm_approval_decisions",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_contact_operation_correlations",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_deal_contact_roles",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_idempotency_receipts",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_legacy_origins",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_opportunity_stage_history",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_person_contact_refs",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_pipeline_access",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_pipeline_rules",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_pipeline_stages",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_record_manager_grants",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_sales_activities",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_tenant_settings",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_user_preferences",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_pipeline_transitions",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_account_contact_refs",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_leads",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_opportunities",
                schema: "CRM");

            migrationBuilder.DropTable(
                name: "crm_pipelines",
                schema: "CRM");
        }
    }
}
