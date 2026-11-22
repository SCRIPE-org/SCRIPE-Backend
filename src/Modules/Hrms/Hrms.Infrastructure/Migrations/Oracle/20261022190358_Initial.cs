using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "HRMS");

            migrationBuilder.CreateTable(
                name: "CERTIFICATIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ISSUER = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ISSUED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CERTIFICATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "EMPLOYMENT_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EMPLOYMENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    START_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_EMPLOYMENT_RECORDS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "HRMS",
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
                name: "OUTBOX_MESSAGES",
                schema: "HRMS",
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
                name: "QUALIFICATIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    INSTITUTION = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    AWARDED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_QUALIFICATIONS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ORGANIZATION_UNIT_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ASSIGNMENT_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_STAFF_ASSIGNMENTS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_AVAILABILITIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    DAY_OF_WEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_TIME = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    END_TIME = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    IS_AVAILABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_STAFF_AVAILABILITIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_COMPETENCIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    COMPETENCY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LEVEL = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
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
                    table.PrimaryKey("PK_STAFF_COMPETENCIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_MEMBERS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IDENTITY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FIRST_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LAST_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(320)",
                        maxLength: 320,
                        nullable: true
                    ),
                    JOB_TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_STAFF_MEMBERS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CERTIFICATIONS_TENANT_ID",
                schema: "HRMS",
                table: "CERTIFICATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EMPLOYMENT_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "EMPLOYMENT_RECORDS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_HRMS_InboxMessages_ProcessedOn",
                schema: "HRMS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_HRMS_OutboxMessages_ProcessedOn",
                schema: "HRMS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_QUALIFICATIONS_TENANT_ID",
                schema: "HRMS",
                table: "QUALIFICATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_ASSIGNMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_AVAILABILITIES_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_AVAILABILITIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_COMPETENCIES_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_COMPETENCIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CERTIFICATIONS", schema: "HRMS");

            migrationBuilder.DropTable(name: "EMPLOYMENT_RECORDS", schema: "HRMS");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "HRMS");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "HRMS");

            migrationBuilder.DropTable(name: "QUALIFICATIONS", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_ASSIGNMENTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_AVAILABILITIES", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_COMPETENCIES", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_MEMBERS", schema: "HRMS");
        }
    }
}
