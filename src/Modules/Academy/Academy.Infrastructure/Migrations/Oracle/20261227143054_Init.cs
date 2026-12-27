using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ACADEMY");

            migrationBuilder.CreateTable(
                name: "AthleteNumberSequences",
                schema: "ACADEMY",
                columns: table => new
                {
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LAST_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteNumberSequences", x => x.TENANT_ID);
                });

            migrationBuilder.CreateTable(
                name: "Athletes",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GUARDIAN_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARY_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MEMBERSHIP_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    PHONE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    QR_CODE_TOKEN = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    FIRST_NAME_EN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LAST_NAME_EN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    FIRST_NAME_AR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    LAST_NAME_AR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "DATE", nullable: false),
                    GENDER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: false),
                    IS_MINOR = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NATIONAL_ID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GUARDIAN_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    GUARDIAN_PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    GUARDIAN_RELATIONSHIP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EMERGENCY_CONTACT_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    EMERGENCY_CONTACT_PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    MEDICAL_CLEARANCE_SIGNED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MEDICAL_NOTES = table.Column<string>(type: "CLOB", nullable: true),
                    GUARDIAN_CONSENT_SIGNED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    INTAKE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_Athletes", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Enrollments",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TRIAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENROLLMENT_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATALOG_PRICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    PRICE_CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    BILLING_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FINANCE_INVOICE_REFERENCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    INVOICED_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    PAID_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    SETTLEMENT_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    EXTERNAL_SETTLEMENT_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    EXTERNAL_SETTLEMENT_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    EXTERNAL_SETTLEMENT_CONFIRMED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXTERNAL_SETTLEMENT_CONFIRMED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_AGE_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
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
                    table.PrimaryKey("PK_Enrollments", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ExternalLocations",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    ADDRESS = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    CONTACT_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    CONTACT_PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    AVAILABILITY_DISCLAIMER = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: false),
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
                    table.PrimaryKey("PK_ExternalLocations", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ACADEMY",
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
                schema: "ACADEMY",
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
                name: "Offerings",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROGRAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SEASON_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EXTERNAL_LOCATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    MAX_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MIN_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENROLLED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATALOG_PRICE_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_Offerings", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "ACADEMY",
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
                name: "Programs",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISCIPLINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "CLOB", nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "CLOB", nullable: true),
                    MIN_AGE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_AGE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GENDER_CRITERIA = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_Programs", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Seasons",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_Seasons", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantSports",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENABLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DISABLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: true),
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
                    table.PrimaryKey("PK_TenantSports", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessions",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GROUP_NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    GROUP_NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    OFFERING_NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    OFFERING_NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    OCCURRENCE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    OBJECTIVES_EN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    OBJECTIVES_AR = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    LOCATION_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXTERNAL_LOCATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LOCATION_NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    LOCATION_NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PARTNER_RESERVATION_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VENUE_RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CANCELLATION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessionSchedulingFences",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REVISION = table.Column<long>(type: "NUMBER(19)", nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessionSchedulingFences", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Trials",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCHEDULED_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    SCHEDULED_TIME = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EVALUATING_COACH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TECHNICAL_RECOMMENDATION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    RECOMMENDED_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TECHNICAL_SCORE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    OVERALL_SCORE = table.Column<decimal>(type: "DECIMAL(4,2)", precision: 4, scale: 2, nullable: true),
                    RUBRIC_BREAKDOWN_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    TECHNICAL_NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    EVALUATED_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    USER_DECISION_NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DECIDED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DECIDED_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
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
                    table.PrimaryKey("PK_Trials", x => x.ID);
                    table.CheckConstraint("CK_Trials_OverallScore_Range", "\"OVERALL_SCORE\" IS NULL OR (\"OVERALL_SCORE\" >= 0 AND \"OVERALL_SCORE\" <= 10)");
                });

            migrationBuilder.CreateTable(
                name: "TrainingGroups",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    MIN_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_MEMBER_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCHEDULE_DESCRIPTION_EN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCHEDULE_DESCRIPTION_AR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SCHEDULE_DAYS_OF_WEEK = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SCHEDULE_START_TIME = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    SCHEDULE_END_TIME = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    SCHEDULE_TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_TrainingGroups", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TrainingGroups_Offerings_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Offerings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceCorrections",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    BEFORE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    AFTER_JSON = table.Column<string>(type: "CLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceCorrections", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AttendanceCorrections_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SessionAttendance",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    RECORDED_BY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ROW_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_SessionAttendance", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SessionAttendance_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrainingSessionCoaches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FULL_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    IS_SUBSTITUTE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TrainingSessionCoaches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TrainingSessionCoaches_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroupCoaches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ASSIGNED_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    UNASSIGNED_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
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
                    table.PrimaryKey("PK_GroupCoaches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GroupCoaches_TrainingGroups_GROUP_ID",
                        column: x => x.GROUP_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingGroups",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GroupMemberships",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENROLLMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRANSFER_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_GroupMemberships", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Athletes_ATHLETE_ID",
                        column: x => x.ATHLETE_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Athletes",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Enrollments_ENROLLMENT_ID",
                        column: x => x.ENROLLMENT_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Enrollments",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_TrainingGroups_GROUP_ID",
                        column: x => x.GROUP_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingGroups",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes",
                column: "QR_CODE_TOKEN",
                unique: true,
                filter: "\"QR_CODE_TOKEN\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_ATHLETE_PROFILE_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "ATHLETE_PROFILE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_CONTACT_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "CONTACT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_MEMBERSHIP_NUMBER",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "MEMBERSHIP_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_PRIMARY_BRANCH_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "PRIMARY_BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_SESSION_ID",
                schema: "ACADEMY",
                table: "AttendanceCorrections",
                column: "SESSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_TENANT_ID_SESSION_ID_ATHLETE_ID_CHANGED_AT_UTC",
                schema: "ACADEMY",
                table: "AttendanceCorrections",
                columns: new[] { "TENANT_ID", "SESSION_ID", "ATHLETE_ID", "CHANGED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_ATHLETE_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "ATHLETE_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_BILLING_STATUS",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "BILLING_STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "OFFERING_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_PAYER_CONTACT_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "PAYER_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLocations_TENANT_ID_BRANCH_ID",
                schema: "ACADEMY",
                table: "ExternalLocations",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                column: "GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TENANT_ID_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                columns: new[] { "TENANT_ID", "GROUP_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TENANT_ID_STAFF_MEMBER_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_ATHLETE_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "ATHLETE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_ENROLLMENT_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "ENROLLMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "GROUP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "ATHLETE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_ENROLLMENT_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "ENROLLMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "GROUP_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "ACADEMY",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "ACADEMY",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ACADEMY_InboxMessages_ProcessedOn",
                schema: "ACADEMY",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_BRANCH_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_PROGRAM_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "PROGRAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_SEASON_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "SEASON_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_ACADEMY_OutboxMessages_ProcessedOn",
                schema: "ACADEMY",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_TENANT_ID_CODE",
                schema: "ACADEMY",
                table: "Programs",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_TENANT_ID_SPORT_ID",
                schema: "ACADEMY",
                table: "Programs",
                columns: new[] { "TENANT_ID", "SPORT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_TENANT_ID_START_DATE_END_DATE",
                schema: "ACADEMY",
                table: "Seasons",
                columns: new[] { "TENANT_ID", "START_DATE", "END_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_SESSION_ID",
                schema: "ACADEMY",
                table: "SessionAttendance",
                column: "SESSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_TENANT_ID_SESSION_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "SessionAttendance",
                columns: new[] { "TENANT_ID", "SESSION_ID", "ATHLETE_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TENANT_ID_IS_ACTIVE",
                schema: "ACADEMY",
                table: "TenantSports",
                columns: new[] { "TENANT_ID", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSports_TENANT_ID_SPORT_ID",
                schema: "ACADEMY",
                table: "TenantSports",
                columns: new[] { "TENANT_ID", "SPORT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_OFFERING_ID",
                schema: "ACADEMY",
                table: "TrainingGroups",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "TrainingGroups",
                columns: new[] { "TENANT_ID", "OFFERING_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "TrainingGroups",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                column: "SESSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TENANT_ID_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                columns: new[] { "TENANT_ID", "SESSION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TENANT_ID_STAFF_MEMBER_ID_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "SESSION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_BRANCH_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "BRANCH_ID", "START_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_GROUP_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "GROUP_ID", "START_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "START_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "ATHLETE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "OFFERING_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "STATUS" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AthleteNumberSequences",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "AttendanceCorrections",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "ExternalLocations",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "GroupCoaches",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "GroupMemberships",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Programs",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Seasons",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "SessionAttendance",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "TenantSports",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "TrainingSessionCoaches",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "TrainingSessionSchedulingFences",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Trials",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Athletes",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Enrollments",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "TrainingGroups",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "TrainingSessions",
                schema: "ACADEMY");

            migrationBuilder.DropTable(
                name: "Offerings",
                schema: "ACADEMY");
        }
    }
}
