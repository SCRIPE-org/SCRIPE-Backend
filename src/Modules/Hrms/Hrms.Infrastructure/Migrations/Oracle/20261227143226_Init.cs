using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "HRMS");

            migrationBuilder.CreateTable(
                name: "CANDIDATES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    FULL_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(320)", maxLength: 320, nullable: true),
                    PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLIED_JOB_TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INTENDED_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INTENDED_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLICATION_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DECISION_REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CONVERTED_STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CANDIDATES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CERTIFICATIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ISSUER = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ISSUED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CERTIFICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_CONTRACTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTRACT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    CONTRACT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SIGNED_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    JOB_TITLE = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LEGAL_EMPLOYER_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    WORKING_HOURS_PER_WEEK = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: true),
                    NOTICE_PERIOD_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    BASE_SALARY = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: true),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: true),
                    DOCUMENT_MEDIA_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DOCUMENT_FILE_NAME = table.Column<string>(type: "VARCHAR2(260)", maxLength: 260, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PREVIOUS_CONTRACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    AMENDMENT_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EMPLOYMENT_CONTRACTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_LIFECYCLE_CHANGES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CHANGE_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    EFFECTIVE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PREVIOUS_SUMMARY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    NEW_SUMMARY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PREVIOUS_HOME_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_HOME_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_PRIMARY_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_PRIMARY_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_DIRECT_MANAGER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NEW_DIRECT_MANAGER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PREVIOUS_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    NEW_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_EMPLOYMENT_LIFECYCLE_CHANGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    EMPLOYMENT_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_EMPLOYMENT_RECORDS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "HRMS",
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
                schema: "HRMS",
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
                name: "JOB_DEFINITIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_JOB_DEFINITIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "JOB_GRADES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    LABEL = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_JOB_GRADES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "LEAVE_BALANCE_MOVEMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LEAVE_BALANCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MOVEMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    BALANCE_AFTER = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REFERENCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_LEAVE_BALANCE_MOVEMENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "LEAVE_BALANCES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAVE_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENTITLED_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    OPENING_BALANCE_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    CARRIED_OVER_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    ADJUSTED_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    USED_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    PRIOR_SERVICE_YEARS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HAS_VERIFIED_DISABILITY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_HAZARDOUS_LOCATION = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COMPANY_POLICY_DAYS_OVERRIDE = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: true),
                    ENTITLEMENT_RULE_APPLIED = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    REQUIRES_REVIEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVIEW_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAVE_BALANCES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "LEAVE_REQUESTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAVE_TYPE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    TOTAL_DAYS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: false),
                    ATTACHMENT_MEDIA_ID = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
                    ATTACHMENT_FILE_NAME = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
                    DECISION_BY_USER_ID = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    DECISION_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DECISION_REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CANCELLATION_REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_BY_USER_ID = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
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
                    table.PrimaryKey("PK_LEAVE_REQUESTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "LEAVE_TYPES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEDUCTS_FROM_ANNUAL_BALANCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MAX_CONSECUTIVE_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAX_DAYS_PER_YEAR = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    REQUIRES_ATTACHMENT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_PAID = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_LEAVE_TYPES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "HRMS",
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
                name: "PAYROLL_PERIODS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MONTH = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PAYROLL_PERIODS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PUBLIC_HOLIDAYS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    YEAR = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PUBLIC_HOLIDAYS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "QUALIFICATIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    INSTITUTION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    AWARDED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_QUALIFICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SHIFT_TEMPLATES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    START_TIME = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: false),
                    END_TIME = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: false),
                    IS_OVERNIGHT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    BREAK_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DURATION_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    GRACE_LATE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_EARLY_DEPARTURE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_SHIFT_TEMPLATES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ORGANIZATION_UNIT_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    ASSIGNMENT_TYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_STAFF_ASSIGNMENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_AVAILABILITIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DAY_OF_WEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_TIME = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    END_TIME = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    IS_AVAILABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_STAFF_AVAILABILITIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_COMPETENCIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    COMPETENCY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LEVEL = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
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
                    table.PrimaryKey("PK_STAFF_COMPETENCIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_DOCUMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOCUMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DOCUMENT_MEDIA_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    FILE_NAME = table.Column<string>(type: "VARCHAR2(260)", maxLength: 260, nullable: false),
                    FILE_SIZE = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    MIME_TYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISSUE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRY_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_CONFIDENTIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_DOCUMENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_MEMBERS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDENTITY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FULL_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    FIRST_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LAST_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(320)", maxLength: 320, nullable: true),
                    PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    JOB_TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMPLOYEE_CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    HIRE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    HOME_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARY_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ADDITIONAL_DEPARTMENT_IDS = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DIRECT_MANAGER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TERMINATION_REASON = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TERMINATION_NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PROBATION_START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PROBATION_END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PROBATION_OUTCOME = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    PROBATION_NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_STAFF_MEMBERS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_PERSONAL_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GENDER = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    NATIONALITY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    MARITAL_STATUS = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: true),
                    MILITARY_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NATIONAL_ID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SOCIAL_INSURANCE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    TAX_ID = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EMERGENCY_CONTACT_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    EMERGENCY_CONTACT_RELATIONSHIP = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EMERGENCY_CONTACT_PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    DEPENDENTS_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BANK_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    BANK_ACCOUNT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    IBAN = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SWIFT_CODE = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: true),
                    MEDICAL_FITNESS_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MEDICAL_CERTIFICATE_EXPIRY_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MEDICAL_RESTRICTIONS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_PERSONAL_RECORDS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WORK_SCHEDULES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    WEEKLY_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    GRACE_LATE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_EARLY_DEPARTURE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_WORK_SCHEDULES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CANDIDATE_ACTIVITIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTIVITY_TYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PREVIOUS_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    NEW_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    SUMMARY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    DETAILS = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PERFORMED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERFORMED_BY_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CANDIDATE_ACTIVITIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CANDIDATE_ACTIVITIES_CANDIDATES_CANDIDATE_ID",
                        column: x => x.CANDIDATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "CANDIDATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CANDIDATE_DOCUMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOCUMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DOCUMENT_MEDIA_ID = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    FILE_NAME = table.Column<string>(type: "VARCHAR2(260)", maxLength: 260, nullable: false),
                    FILE_SIZE = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    MIME_TYPE = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CANDIDATE_DOCUMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CANDIDATE_DOCUMENTS_CANDIDATES_CANDIDATE_ID",
                        column: x => x.CANDIDATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "CANDIDATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CANDIDATE_INTERVIEWS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROUND_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    INTERVIEW_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCHEDULED_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SCHEDULED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    INTERVIEWER_STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INTERVIEWER_NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LOCATION_OR_LINK = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCORE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    RECOMMENDATION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EVALUATION_SUMMARY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RESCHEDULED_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RESCHEDULE_REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CANCELLATION_REASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CANDIDATE_INTERVIEWS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CANDIDATE_INTERVIEWS_CANDIDATES_CANDIDATE_ID",
                        column: x => x.CANDIDATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "CANDIDATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYROLL_RUNS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_PERIOD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RUN_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    RUN_DATE = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_GROSS_EARNINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_NET_PAYABLE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    TOTAL_EMPLOYEES_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEEDS_REVIEW_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    FINALIZED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    FINALIZED_BY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PAYMENT_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYMENT_REFERENCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    PAYMENT_METHOD = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    PAYMENT_REPORTED_AT_UTC = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    PAYMENT_REPORTED_BY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_PAYROLL_RUNS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_RUNS_PAYROLL_PERIODS_PAYROLL_PERIOD_ID",
                        column: x => x.PAYROLL_PERIOD_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_PERIODS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "COMPENSATION_COMPONENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FREQUENCY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    EFFECTIVE_FROM = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_TO = table.Column<DateTime>(type: "DATE", nullable: true),
                    IS_TAXABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_SUBJECT_TO_SOCIAL_INSURANCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CANCELLATION_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_COMPENSATION_COMPONENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPENSATION_COMPONENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "COMPENSATION_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WAGE_BASIS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BASE_RATE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    EFFECTIVE_FROM = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_TO = table.Column<DateTime>(type: "DATE", nullable: true),
                    SOURCE_CONTRACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CHANGE_REASON = table.Column<string>(type: "VARCHAR2(250)", maxLength: 250, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COMPENSATION_RECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_COMPENSATION_RECORDS_EMPLOYMENT_CONTRACTS_SOURCE_CONTRACT_ID",
                        column: x => x.SOURCE_CONTRACT_ID,
                        principalSchema: "HRMS",
                        principalTable: "EMPLOYMENT_CONTRACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_COMPENSATION_RECORDS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_SHIFT_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SHIFT_TEMPLATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    CUSTOM_START_TIME = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    CUSTOM_END_TIME = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_SHIFT_ASSIGNMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_STAFF_SHIFT_ASSIGNMENTS_SHIFT_TEMPLATES_SHIFT_TEMPLATE_ID",
                        column: x => x.SHIFT_TEMPLATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "SHIFT_TEMPLATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_STAFF_SHIFT_ASSIGNMENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ATTENDANCE_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    CHECK_IN_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CHECK_OUT_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    TOTAL_WORKED_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    SOURCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SHIFT_TEMPLATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIMEZONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    EXTERNAL_ROW_KEY = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    IS_MANUALLY_CORRECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    LATE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EARLY_DEPARTURE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_LATE_WITHIN_GRACE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_LATE_EXCEEDING_GRACE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_EARLY_DEPARTURE_WITHIN_GRACE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_EARLY_DEPARTURE_EXCEEDING_GRACE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    RECORDED_OVERTIME_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPROVED_OVERTIME_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_OVERTIME_APPROVED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    OVERTIME_APPROVED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OVERTIME_APPROVED_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    OVERTIME_APPROVAL_NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_CONFIRMED_ABSENCE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CONFIRMED_ABSENCE_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CONFIRMED_ABSENCE_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONFIRMED_ABSENCE_AT = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    LEAVE_REQUEST_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_ATTENDANCE_RECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_LEAVE_REQUESTS_LEAVE_REQUEST_ID",
                        column: x => x.LEAVE_REQUEST_ID,
                        principalSchema: "HRMS",
                        principalTable: "LEAVE_REQUESTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_SHIFT_TEMPLATES_SHIFT_TEMPLATE_ID",
                        column: x => x.SHIFT_TEMPLATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "SHIFT_TEMPLATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "STAFF_SCHEDULE_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EFFECTIVE_START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_SCHEDULE_ASSIGNMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_STAFF_SCHEDULE_ASSIGNMENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_STAFF_SCHEDULE_ASSIGNMENTS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WORK_SCHEDULE_DAYS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DAY_OF_WEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_WORKING_DAY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    START_TIME = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true),
                    END_TIME = table.Column<TimeSpan>(type: "INTERVAL DAY(8) TO SECOND(7)", nullable: true),
                    BREAK_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPECTED_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_WORK_SCHEDULE_DAYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WORK_SCHEDULE_DAYS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYROLL_EMPLOYEE_RESULTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_RUN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WAGE_BASIS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BASE_RATE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    BASE_EARNINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    RECURRING_ALLOWANCES = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    ONE_OFF_EARNINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    APPROVED_OVERTIME_EARNINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    RECORDED_DEDUCTIONS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    GROSS_EARNINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    EMPLOYEE_STATUTORY_WITHHOLDINGS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    EMPLOYER_STATUTORY_CONTRIBUTIONS = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    NET_PAYABLE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    REQUIRES_REVIEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REVIEW_REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_PAYROLL_EMPLOYEE_RESULTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_RUNS_PAYROLL_RUN_ID",
                        column: x => x.PAYROLL_RUN_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_RUNS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PAYROLL_EMPLOYEE_RESULTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ATTENDANCE_RECORD_CORRECTIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTENDANCE_RECORD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUS_CHECK_IN_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    PREVIOUS_CHECK_OUT_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    NEW_CHECK_IN_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    NEW_CHECK_OUT_TIME = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    PREVIOUS_WORKED_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    NEW_WORKED_HOURS = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CORRECTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CORRECTED_BY_USER_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_ATTENDANCE_RECORD_CORRECTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORD_CORRECTIONS_ATTENDANCE_RECORDS_ATTENDANCE_RECORD_ID",
                        column: x => x.ATTENDANCE_RECORD_ID,
                        principalSchema: "HRMS",
                        principalTable: "ATTENDANCE_RECORDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYROLL_LINE_ITEMS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYROLL_EMPLOYEE_RESULT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CALCULATION_DETAILS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_PENDING_REVIEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PAYROLL_LINE_ITEMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYROLL_LINE_ITEMS_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_EMPLOYEE_RESULT_ID",
                        column: x => x.PAYROLL_EMPLOYEE_RESULT_ID,
                        principalSchema: "HRMS",
                        principalTable: "PAYROLL_EMPLOYEE_RESULTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORD_CORRECTIONS_ATTENDANCE_RECORD_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORD_CORRECTIONS",
                column: "ATTENDANCE_RECORD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORD_CORRECTIONS_TENANT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORD_CORRECTIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "LEAVE_REQUEST_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_SHIFT_TEMPLATE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "SHIFT_TEMPLATE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_DATE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_STAFF_MEMBER_ID_DATE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DATE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "WORK_SCHEDULE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                column: "CANDIDATE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_TENANT_ID_CANDIDATE_ID_OCCURRED_AT_UTC",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                column: "CANDIDATE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_TENANT_ID_CANDIDATE_ID_DOCUMENT_TYPE",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "DOCUMENT_TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                column: "CANDIDATE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID_CANDIDATE_ID_ROUND_NUMBER",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "ROUND_NUMBER" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_CANDIDATE_CODE",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "CANDIDATE_CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_CONVERTED_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "CONVERTED_STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_INTENDED_BRANCH_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "INTENDED_BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_INTENDED_DEPARTMENT_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "INTENDED_DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CERTIFICATIONS_TENANT_ID",
                schema: "HRMS",
                table: "CERTIFICATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_CATEGORY",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "CATEGORY" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_FROM",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_FROM" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_COMPONENTS_TENANT_ID_STAFF_MEMBER_ID_STATUS",
                schema: "HRMS",
                table: "COMPENSATION_COMPONENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_SOURCE_CONTRACT_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "SOURCE_CONTRACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_FROM",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_FROM" });

            migrationBuilder.CreateIndex(
                name: "IX_COMPENSATION_RECORDS_TENANT_ID_STAFF_MEMBER_ID_IS_ACTIVE",
                schema: "HRMS",
                table: "COMPENSATION_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_CONTRACT_NUMBER",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "CONTRACT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_END_DATE",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "END_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_CONTRACTS_TENANT_ID_STAFF_MEMBER_ID_IS_ACTIVE",
                schema: "HRMS",
                table: "EMPLOYMENT_CONTRACTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_LIFECYCLE_CHANGES_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_DATE",
                schema: "HRMS",
                table: "EMPLOYMENT_LIFECYCLE_CHANGES",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_RECORDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "HRMS",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "HRMS",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HRMS_InboxMessages_ProcessedOn",
                schema: "HRMS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_JOB_DEFINITIONS_TENANT_ID",
                schema: "HRMS",
                table: "JOB_DEFINITIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_JOB_DEFINITIONS_TENANT_ID_CODE",
                schema: "HRMS",
                table: "JOB_DEFINITIONS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JOB_GRADES_TENANT_ID",
                schema: "HRMS",
                table: "JOB_GRADES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_JOB_GRADES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "JOB_GRADES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_LEAVE_BALANCE_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                column: "LEAVE_BALANCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" });

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCES_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_BALANCES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCES_TENANT_ID_STAFF_MEMBER_ID_LEAVE_YEAR",
                schema: "HRMS",
                table: "LEAVE_BALANCES",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "LEAVE_YEAR" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID_STAFF_MEMBER_ID_START_DATE_END_DATE",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "START_DATE", "END_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID_STAFF_MEMBER_ID_STATUS",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_TYPES_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_TYPES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_TYPES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "LEAVE_TYPES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_HRMS_OutboxMessages_ProcessedOn",
                schema: "HRMS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_PAYROLL_RUN_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "PAYROLL_RUN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_EMPLOYEE_RESULTS_TENANT_ID_PAYROLL_RUN_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "PAYROLL_EMPLOYEE_RESULTS",
                columns: new[] { "TENANT_ID", "PAYROLL_RUN_ID", "STAFF_MEMBER_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_PAYROLL_EMPLOYEE_RESULT_ID",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                column: "PAYROLL_EMPLOYEE_RESULT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_LINE_ITEMS_TENANT_ID_PAYROLL_EMPLOYEE_RESULT_ID_LINE_TYPE",
                schema: "HRMS",
                table: "PAYROLL_LINE_ITEMS",
                columns: new[] { "TENANT_ID", "PAYROLL_EMPLOYEE_RESULT_ID", "LINE_TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_PERIODS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_PERIODS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_PERIODS_TENANT_ID_YEAR_MONTH",
                schema: "HRMS",
                table: "PAYROLL_PERIODS",
                columns: new[] { "TENANT_ID", "YEAR", "MONTH" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_PAYROLL_PERIOD_ID",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                column: "PAYROLL_PERIOD_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID_RUN_NUMBER",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                columns: new[] { "TENANT_ID", "RUN_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYROLL_RUNS_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "PAYROLL_RUNS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_PUBLIC_HOLIDAYS_TENANT_ID",
                schema: "HRMS",
                table: "PUBLIC_HOLIDAYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PUBLIC_HOLIDAYS_TENANT_ID_DATE_BRANCH_ID",
                schema: "HRMS",
                table: "PUBLIC_HOLIDAYS",
                columns: new[] { "TENANT_ID", "DATE", "BRANCH_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"BRANCH_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QUALIFICATIONS_TENANT_ID",
                schema: "HRMS",
                table: "QUALIFICATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SHIFT_TEMPLATES_TENANT_ID",
                schema: "HRMS",
                table: "SHIFT_TEMPLATES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SHIFT_TEMPLATES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "SHIFT_TEMPLATES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_ASSIGNMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_AVAILABILITIES_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_AVAILABILITIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_COMPETENCIES_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_COMPETENCIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID_EXPIRY_DATE",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                columns: new[] { "TENANT_ID", "EXPIRY_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_DOCUMENTS_TENANT_ID_STAFF_MEMBER_ID_DOCUMENT_TYPE",
                schema: "HRMS",
                table: "STAFF_DOCUMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DOCUMENT_TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_DIRECT_MANAGER_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "DIRECT_MANAGER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_HOME_BRANCH_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "HOME_BRANCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_PRIMARY_DEPARTMENT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "PRIMARY_DEPARTMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID_EMPLOYEE_CODE",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                columns: new[] { "TENANT_ID", "EMPLOYEE_CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID_NATIONAL_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                columns: new[] { "TENANT_ID", "NATIONAL_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_PERSONAL_RECORDS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_PERSONAL_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_START_DATE",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_START_DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "WORK_SCHEDULE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_SHIFT_TEMPLATE_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "SHIFT_TEMPLATE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "STAFF_MEMBER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID_DATE",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DATE" });

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_TENANT_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_TENANT_ID_WORK_SCHEDULE_ID_DAY_OF_WEEK",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                columns: new[] { "TENANT_ID", "WORK_SCHEDULE_ID", "DAY_OF_WEEK" });

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                column: "WORK_SCHEDULE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULES_TENANT_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "WORK_SCHEDULES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ATTENDANCE_RECORD_CORRECTIONS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CANDIDATE_ACTIVITIES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CANDIDATE_DOCUMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CANDIDATE_INTERVIEWS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CERTIFICATIONS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "COMPENSATION_COMPONENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "COMPENSATION_RECORDS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "EMPLOYMENT_LIFECYCLE_CHANGES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "EMPLOYMENT_RECORDS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "JOB_DEFINITIONS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "JOB_GRADES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "LEAVE_BALANCE_MOVEMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "LEAVE_BALANCES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "LEAVE_TYPES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PAYROLL_LINE_ITEMS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PUBLIC_HOLIDAYS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "QUALIFICATIONS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_ASSIGNMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_AVAILABILITIES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_COMPETENCIES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_DOCUMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_PERSONAL_RECORDS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_SCHEDULE_ASSIGNMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_SHIFT_ASSIGNMENTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "WORK_SCHEDULE_DAYS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "ATTENDANCE_RECORDS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "CANDIDATES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "EMPLOYMENT_CONTRACTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PAYROLL_EMPLOYEE_RESULTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "LEAVE_REQUESTS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "SHIFT_TEMPLATES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "WORK_SCHEDULES",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PAYROLL_RUNS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "STAFF_MEMBERS",
                schema: "HRMS");

            migrationBuilder.DropTable(
                name: "PAYROLL_PERIODS",
                schema: "HRMS");
        }
    }
}
