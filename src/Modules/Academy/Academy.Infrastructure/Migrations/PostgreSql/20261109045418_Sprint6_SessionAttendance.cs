using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Sprint6_SessionAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceBulkReceipts",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    response_json = table.Column<string>(type: "text", nullable: false),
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
                name: "AttendanceCorrections",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    before_json = table.Column<string>(type: "text", nullable: false),
                    after_json = table.Column<string>(type: "text", nullable: false),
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
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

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
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    row_version = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_SessionAttendance", x => x.id);
                    table.ForeignKey(
                        name: "FK_SessionAttendance_TrainingSessions_session_id",
                        column: x => x.session_id,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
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
                name: "IX_AttendanceCorrections_session_id",
                schema: "academy",
                table: "AttendanceCorrections",
                column: "session_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_tenant_id_session_id_athlete_id_chang~",
                schema: "academy",
                table: "AttendanceCorrections",
                columns: new[] { "tenant_id", "session_id", "athlete_id", "changed_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_session_id",
                schema: "academy",
                table: "SessionAttendance",
                column: "session_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_tenant_id_session_id_athlete_id",
                schema: "academy",
                table: "SessionAttendance",
                columns: new[] { "tenant_id", "session_id", "athlete_id" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceBulkReceipts", schema: "academy");

            migrationBuilder.DropTable(name: "AttendanceCorrections", schema: "academy");

            migrationBuilder.DropTable(name: "SessionAttendance", schema: "academy");
        }
    }
}
