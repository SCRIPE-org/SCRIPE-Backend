using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Sprint6_SessionAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceBulkReceipts",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FINGERPRINT = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    RESPONSE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceBulkReceipts", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AttendanceBulkReceipts_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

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
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    BEFORE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    AFTER_JSON = table.Column<string>(type: "CLOB", nullable: false),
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
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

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
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RECORDED_BY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ROW_VERSION = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_SessionAttendance", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SessionAttendance_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_SESSION_ID",
                schema: "ACADEMY",
                table: "AttendanceBulkReceipts",
                column: "SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_TENANT_ID_SESSION_ID_ACTOR_ID_IDEMPOTENCY_KEY",
                schema: "ACADEMY",
                table: "AttendanceBulkReceipts",
                columns: new[] { "TENANT_ID", "SESSION_ID", "ACTOR_ID", "IDEMPOTENCY_KEY" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_SESSION_ID",
                schema: "ACADEMY",
                table: "AttendanceCorrections",
                column: "SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_TENANT_ID_SESSION_ID_ATHLETE_ID_CHANGED_AT_UTC",
                schema: "ACADEMY",
                table: "AttendanceCorrections",
                columns: new[] { "TENANT_ID", "SESSION_ID", "ATHLETE_ID", "CHANGED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_SESSION_ID",
                schema: "ACADEMY",
                table: "SessionAttendance",
                column: "SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionAttendance_TENANT_ID_SESSION_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "SessionAttendance",
                columns: new[] { "TENANT_ID", "SESSION_ID", "ATHLETE_ID" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceBulkReceipts", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "AttendanceCorrections", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "SessionAttendance", schema: "ACADEMY");
        }
    }
}
