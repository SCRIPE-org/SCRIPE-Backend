using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "ACADEMY");
            migrationBuilder.CreateTable(
                name: "Athletes",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GUARDIAN_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARY_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIRST_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LAST_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    FIRST_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    LAST_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "DATE", nullable: false),
                    GENDER = table.Column<string>(
                        type: "VARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    IS_MINOR = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NATIONAL_ID = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    GUARDIAN_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    GUARDIAN_PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    GUARDIAN_RELATIONSHIP = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    EMERGENCY_CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    EMERGENCY_CONTACT_PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    MEDICAL_CLEARANCE_SIGNED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    MEDICAL_NOTES = table.Column<string>(type: "CLOB", nullable: true),
                    GUARDIAN_CONSENT_SIGNED = table.Column<bool>(
                        type: "NUMBER(1)",
                        nullable: false
                    ),
                    INTAKE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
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
                    table.PrimaryKey("PK_Athletes", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "Enrollments",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TRIAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENROLLMENT_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATALOG_PRICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    PRICE_CURRENCY = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    BILLING_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FINANCE_INVOICE_REFERENCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    INVOICED_AT = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    PAID_AT = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enrollments", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "ExternalLocations",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    ADDRESS = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    CONTACT_PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    AVAILABILITY_DISCLAIMER = table.Column<string>(
                        type: "VARCHAR2(250)",
                        maxLength: 250,
                        nullable: false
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
                    table.PrimaryKey("PK_ExternalLocations", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "ACADEMY",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                }
            );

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
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    MAX_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MIN_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ENROLLED_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CATALOG_PRICE_DEFINITION_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(8)",
                        rowVersion: true,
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
                    table.PrimaryKey("PK_Offerings", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "Programs",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISCIPLINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_Programs", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "Seasons",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_Seasons", x => x.ID);
                }
            );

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
                    SCHEDULED_TIME = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EVALUATING_COACH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TECHNICAL_RECOMMENDATION = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    RECOMMENDED_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TECHNICAL_SCORE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TECHNICAL_NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    EVALUATED_AT = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    ADMIN_DECISION_NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    DECIDED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DECIDED_AT = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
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
                    table.PrimaryKey("PK_Trials", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_ATHLETE_PROFILE_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "ATHLETE_PROFILE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_PARTY_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "PARTY_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_TENANT_ID_PRIMARY_BRANCH_ID",
                schema: "ACADEMY",
                table: "Athletes",
                columns: new[] { "TENANT_ID", "PRIMARY_BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_ATHLETE_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "ATHLETE_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_BILLING_STATUS",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "BILLING_STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "OFFERING_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_PAYER_PARTY_ID",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "PAYER_PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "Enrollments",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLocations_TENANT_ID_BRANCH_ID",
                schema: "ACADEMY",
                table: "ExternalLocations",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ACADEMY_InboxMessages_ProcessedOn",
                schema: "ACADEMY",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_BRANCH_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_PROGRAM_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "PROGRAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TENANT_ID_SEASON_ID",
                schema: "ACADEMY",
                table: "Offerings",
                columns: new[] { "TENANT_ID", "SEASON_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ACADEMY_OutboxMessages_ProcessedOn",
                schema: "ACADEMY",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Programs_TENANT_ID_CODE",
                schema: "ACADEMY",
                table: "Programs",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Programs_TENANT_ID_SPORT_ID",
                schema: "ACADEMY",
                table: "Programs",
                columns: new[] { "TENANT_ID", "SPORT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Seasons_TENANT_ID_START_DATE_END_DATE",
                schema: "ACADEMY",
                table: "Seasons",
                columns: new[] { "TENANT_ID", "START_DATE", "END_DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "ATHLETE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "OFFERING_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Trials_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "Trials",
                columns: new[] { "TENANT_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Athletes", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "Enrollments", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "ExternalLocations", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "Offerings", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "Programs", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "Seasons", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "Trials", schema: "ACADEMY");
        }
    }
}
