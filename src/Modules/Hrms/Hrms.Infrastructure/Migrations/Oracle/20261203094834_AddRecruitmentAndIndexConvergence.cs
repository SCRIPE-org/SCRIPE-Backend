using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddRecruitmentAndIndexConvergence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS"
            );

            migrationBuilder.CreateTable(
                name: "CANDIDATES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    FULL_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(320)",
                        maxLength: 320,
                        nullable: true
                    ),
                    PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    JOB_DEFINITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLIED_JOB_TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    JOB_GRADE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INTENDED_BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INTENDED_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLICATION_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SOURCE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DECISION_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CONVERTED_STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONVERTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CANDIDATES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "CANDIDATE_ACTIVITIES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTIVITY_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PREVIOUS_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    NEW_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    SUMMARY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    DETAILS = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PERFORMED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PERFORMED_BY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CANDIDATE_DOCUMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CANDIDATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOCUMENT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DOCUMENT_MEDIA_ID = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    FILE_NAME = table.Column<string>(
                        type: "VARCHAR2(260)",
                        maxLength: 260,
                        nullable: false
                    ),
                    FILE_SIZE = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    MIME_TYPE = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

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
                    SCHEDULED_START_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    SCHEDULED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    INTERVIEWER_STAFF_MEMBER_ID = table.Column<Guid>(
                        type: "RAW(16)",
                        nullable: true
                    ),
                    INTERVIEWER_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LOCATION_OR_LINK = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCORE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    RECOMMENDATION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EVALUATION_SUMMARY = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RESCHEDULED_FROM_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    RESCHEDULE_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CANCELLATION_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                column: "CANDIDATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_ACTIVITIES_TENANT_ID_CANDIDATE_ID_OCCURRED_AT_UTC",
                schema: "HRMS",
                table: "CANDIDATE_ACTIVITIES",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "OCCURRED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                column: "CANDIDATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_DOCUMENTS_TENANT_ID_CANDIDATE_ID_DOCUMENT_TYPE",
                schema: "HRMS",
                table: "CANDIDATE_DOCUMENTS",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "DOCUMENT_TYPE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_CANDIDATE_ID",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                column: "CANDIDATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID_CANDIDATE_ID_ROUND_NUMBER",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                columns: new[] { "TENANT_ID", "CANDIDATE_ID", "ROUND_NUMBER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATE_INTERVIEWS_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_CANDIDATE_CODE",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "CANDIDATE_CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_CONVERTED_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "CONVERTED_STAFF_MEMBER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_INTENDED_BRANCH_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "INTENDED_BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_INTENDED_DEPARTMENT_ID",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "INTENDED_DEPARTMENT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CANDIDATES_TENANT_ID_STATUS",
                schema: "HRMS",
                table: "CANDIDATES",
                columns: new[] { "TENANT_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CANDIDATE_ACTIVITIES", schema: "HRMS");

            migrationBuilder.DropTable(name: "CANDIDATE_DOCUMENTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "CANDIDATE_INTERVIEWS", schema: "HRMS");

            migrationBuilder.DropTable(name: "CANDIDATES", schema: "HRMS");

            migrationBuilder.DropIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_BALANCE_MOVEMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "HRMS",
                table: "LEAVE_BALANCE_MOVEMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true
            );
        }
    }
}
