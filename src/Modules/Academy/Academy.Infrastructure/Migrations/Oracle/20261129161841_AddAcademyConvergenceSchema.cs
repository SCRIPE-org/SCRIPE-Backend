using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAcademyConvergenceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceBulkReceipts", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "SessionNotificationDispatches", schema: "ACADEMY");

            migrationBuilder.DropIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes"
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "ACADEMY",
                table: "Seasons",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_AGE_OVERRIDE",
                schema: "ACADEMY",
                table: "Enrollments",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    OPERATION = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: true
                    ),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes",
                column: "QR_CODE_TOKEN",
                unique: true,
                filter: "\"QR_CODE_TOKEN\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "ACADEMY",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "ACADEMY",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "IDEMPOTENCY_RECEIPTS", schema: "ACADEMY");

            migrationBuilder.DropIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes"
            );

            migrationBuilder.DropColumn(name: "ROW_VERSION", schema: "ACADEMY", table: "Seasons");

            migrationBuilder.DropColumn(
                name: "IS_AGE_OVERRIDE",
                schema: "ACADEMY",
                table: "Enrollments"
            );

            migrationBuilder.CreateTable(
                name: "AttendanceBulkReceipts",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FINGERPRINT = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    IDEMPOTENCY_KEY = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESPONSE_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                name: "SessionNotificationDispatches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DISPATCHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LOCALE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    NOTIFICATION_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RECIPIENT_ROLE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SCHEDULE_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionNotificationDispatches", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QR_CODE_TOKEN",
                schema: "ACADEMY",
                table: "Athletes",
                column: "QR_CODE_TOKEN"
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
                name: "IX_SessionNotificationDispatches_TENANT_ID_SESSION_ID",
                schema: "ACADEMY",
                table: "SessionNotificationDispatches",
                columns: new[] { "TENANT_ID", "SESSION_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionNotificationDispatches_TENANT_ID_SESSION_ID_NOTIFICATION_TYPE_TARGET_USER_ID_SCHEDULE_START_UTC",
                schema: "ACADEMY",
                table: "SessionNotificationDispatches",
                columns: new[]
                {
                    "TENANT_ID",
                    "SESSION_ID",
                    "NOTIFICATION_TYPE",
                    "TARGET_USER_ID",
                    "SCHEDULE_START_UTC",
                },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }
    }
}
