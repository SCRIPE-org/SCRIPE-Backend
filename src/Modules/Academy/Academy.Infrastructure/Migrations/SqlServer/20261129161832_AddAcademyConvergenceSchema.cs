using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAcademyConvergenceSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceBulkReceipts", schema: "academy");

            migrationBuilder.DropTable(name: "SessionNotificationDispatches", schema: "academy");

            migrationBuilder.DropIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "academy",
                table: "Seasons",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsAgeOverride",
                schema: "academy",
                table: "Enrollments",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.CreateTable(
                name: "IdempotencyReceipts",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Operation = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KeyHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PayloadHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsEncrypted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyReceipts", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes",
                column: "QrCodeToken",
                unique: true,
                filter: "[QrCodeToken] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "academy",
                table: "IdempotencyReceipts",
                column: "ExpiresAtUtc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "academy",
                table: "IdempotencyReceipts",
                columns: new[] { "TenantId", "ActorKey", "Operation", "KeyHash" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "IdempotencyReceipts", schema: "academy");

            migrationBuilder.DropIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes"
            );

            migrationBuilder.DropColumn(name: "RowVersion", schema: "academy", table: "Seasons");

            migrationBuilder.DropColumn(
                name: "IsAgeOverride",
                schema: "academy",
                table: "Enrollments"
            );

            migrationBuilder.CreateTable(
                name: "AttendanceBulkReceipts",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fingerprint = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceBulkReceipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceBulkReceipts_TrainingSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "SessionNotificationDispatches",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    Locale = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    NotificationType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RecipientRole = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ScheduleStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionNotificationDispatches", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Athletes_QrCodeToken",
                schema: "academy",
                table: "Athletes",
                column: "QrCodeToken"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_SessionId",
                schema: "academy",
                table: "AttendanceBulkReceipts",
                column: "SessionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceBulkReceipts_TenantId_SessionId_ActorId_IdempotencyKey",
                schema: "academy",
                table: "AttendanceBulkReceipts",
                columns: new[] { "TenantId", "SessionId", "ActorId", "IdempotencyKey" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionNotificationDispatches_TenantId_SessionId",
                schema: "academy",
                table: "SessionNotificationDispatches",
                columns: new[] { "TenantId", "SessionId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SessionNotificationDispatches_TenantId_SessionId_NotificationType_TargetUserId_ScheduleStartUtc",
                schema: "academy",
                table: "SessionNotificationDispatches",
                columns: new[]
                {
                    "TenantId",
                    "SessionId",
                    "NotificationType",
                    "TargetUserId",
                    "ScheduleStartUtc",
                },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }
    }
}
