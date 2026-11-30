using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    public partial class Sprint8_SessionLifecycleNotifications : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SessionNotificationDispatches",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotificationType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    TargetUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduleStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecipientRole = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Locale = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionNotificationDispatches", x => x.Id);
                }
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

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SessionNotificationDispatches", schema: "academy");
        }
    }
}
