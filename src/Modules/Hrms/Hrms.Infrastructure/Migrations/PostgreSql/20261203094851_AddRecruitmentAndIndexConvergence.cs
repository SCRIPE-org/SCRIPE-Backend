using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddRecruitmentAndIndexConvergence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements"
            );

            migrationBuilder.CreateTable(
                name: "candidates",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    full_name = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    email = table.Column<string>(
                        type: "character varying(320)",
                        maxLength: 320,
                        nullable: true
                    ),
                    phone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    job_definition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    applied_job_title = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    job_grade_id = table.Column<Guid>(type: "uuid", nullable: true),
                    intended_branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    intended_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    application_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    source = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    decision_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    converted_staff_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    converted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    converted_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                        type: "character varying(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_candidates", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "candidate_activities",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    previous_status = table.Column<int>(type: "integer", nullable: true),
                    new_status = table.Column<int>(type: "integer", nullable: true),
                    summary = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    details = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    performed_by_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    occurred_at_utc = table.Column<DateTime>(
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
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_candidate_activities", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_activities_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "candidate_documents",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_type = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    document_media_id = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    file_name = table.Column<string>(
                        type: "character varying(260)",
                        maxLength: 260,
                        nullable: false
                    ),
                    file_size = table.Column<long>(type: "bigint", nullable: true),
                    mime_type = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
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
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_candidate_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_documents_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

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
                    scheduled_start_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    scheduled_end_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    interviewer_staff_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    interviewer_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    location_or_link = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: true),
                    recommendation = table.Column<int>(type: "integer", nullable: false),
                    evaluation_summary = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    rescheduled_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    reschedule_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    cancellation_reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                        type: "character varying(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_candidate_interviews", x => x.id);
                    table.ForeignKey(
                        name: "FK_candidate_interviews_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hrms",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true,
                filter: "\"idempotency_key\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_candidate_id",
                schema: "hrms",
                table: "candidate_activities",
                column: "candidate_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_tenant_id",
                schema: "hrms",
                table: "candidate_activities",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_activities_tenant_id_candidate_id_occurred_at_utc",
                schema: "hrms",
                table: "candidate_activities",
                columns: new[] { "tenant_id", "candidate_id", "occurred_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_candidate_id",
                schema: "hrms",
                table: "candidate_documents",
                column: "candidate_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_tenant_id",
                schema: "hrms",
                table: "candidate_documents",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_documents_tenant_id_candidate_id_document_type",
                schema: "hrms",
                table: "candidate_documents",
                columns: new[] { "tenant_id", "candidate_id", "document_type" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_candidate_id",
                schema: "hrms",
                table: "candidate_interviews",
                column: "candidate_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id",
                schema: "hrms",
                table: "candidate_interviews",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id_candidate_id_round_number",
                schema: "hrms",
                table: "candidate_interviews",
                columns: new[] { "tenant_id", "candidate_id", "round_number" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidate_interviews_tenant_id_status",
                schema: "hrms",
                table: "candidate_interviews",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id",
                schema: "hrms",
                table: "candidates",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_candidate_code",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "candidate_code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_converted_staff_member_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "converted_staff_member_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_intended_branch_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "intended_branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_intended_department_id",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "intended_department_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_status",
                schema: "hrms",
                table: "candidates",
                columns: new[] { "tenant_id", "status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "candidate_activities", schema: "hrms");

            migrationBuilder.DropTable(name: "candidate_documents", schema: "hrms");

            migrationBuilder.DropTable(name: "candidate_interviews", schema: "hrms");

            migrationBuilder.DropTable(name: "candidates", schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements"
            );

            migrationBuilder.CreateIndex(
                name: "IX_leave_balance_movements_tenant_id_idempotency_key",
                schema: "hrms",
                table: "leave_balance_movements",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );
        }
    }
}
