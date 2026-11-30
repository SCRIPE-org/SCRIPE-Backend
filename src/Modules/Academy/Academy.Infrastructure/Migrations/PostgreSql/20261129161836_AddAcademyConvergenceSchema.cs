using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddAcademyConvergenceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceBulkReceipts", schema: "academy");

            migrationBuilder.DropTable(name: "SessionNotificationDispatches", schema: "academy");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials"
            );

            migrationBuilder.DropIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.AlterColumn<string>(
                name: "rubric_breakdown_json",
                schema: "academy",
                table: "Trials",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldNullable: true
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                schema: "academy",
                table: "Seasons",
                type: "bytea",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_age_override",
                schema: "academy",
                table: "Enrollments",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "idempotency_receipts",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    operation = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    key_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    payload_hash = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    snapshot_json = table.Column<string>(type: "text", nullable: true),
                    is_encrypted = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    completed_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    lease_expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_receipts", x => x.id);
                }
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials",
                sql: "\"overall_score\" IS NULL OR (\"overall_score\" >= 0 AND \"overall_score\" <= 10)"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes",
                column: "qr_code_token",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "academy",
                table: "idempotency_receipts",
                column: "expires_at_utc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "academy",
                table: "idempotency_receipts",
                columns: new[] { "tenant_id", "actor_key", "operation", "key_hash" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "idempotency_receipts", schema: "academy");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials"
            );

            migrationBuilder.DropIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.DropColumn(name: "row_version", schema: "academy", table: "Seasons");

            migrationBuilder.DropColumn(
                name: "is_age_override",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.AlterColumn<string>(
                name: "rubric_breakdown_json",
                schema: "academy",
                table: "Trials",
                type: "jsonb",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.CreateTable(
                name: "AttendanceBulkReceipts",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                    response_json = table.Column<string>(type: "text", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceBulkReceipts", x => x.id);
                    table.ForeignKey(
                        name: "FK_AttendanceBulkReceipts_TrainingSessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "SessionNotificationDispatches",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    dispatched_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    locale = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    notification_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    recipient_role = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    schedule_start_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionNotificationDispatches", x => x.id);
                }
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials",
                sql: "overall_score IS NULL OR (overall_score >= 0 AND overall_score <= 10)"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_qr_code_token",
                schema: "academy",
                table: "Athletes",
                column: "qr_code_token"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_session_id",
                schema: "academy",
                table: "AttendanceBulkReceipts",
                column: "session_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_tenant_id_session_id_actor_id_idempo~",
                schema: "academy",
                table: "AttendanceBulkReceipts",
                columns: new[] { "tenant_id", "session_id", "actor_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionNotificationDispatches_tenant_id_session_id",
                schema: "academy",
                table: "SessionNotificationDispatches",
                columns: new[] { "tenant_id", "session_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionNotificationDispatches_tenant_id_session_id_notifica~",
                schema: "academy",
                table: "SessionNotificationDispatches",
                columns: new[]
                {
                    "tenant_id",
                    "session_id",
                    "notification_type",
                    "target_user_id",
                    "schedule_start_utc",
                },
                unique: true
            );
        }
    }
}
