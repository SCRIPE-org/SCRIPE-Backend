using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddNotificationDispatchAndBilingualContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BodyAr",
                schema: "identity",
                table: "UserNotifications",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "BodyEn",
                schema: "identity",
                table: "UserNotifications",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TitleAr",
                schema: "identity",
                table: "UserNotifications",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                schema: "identity",
                table: "UserNotifications",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "NotificationDispatches",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ScopeTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DispatchKey = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TargetUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetType = table.Column<string>(
                        type: "nvarchar(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    Category = table.Column<string>(
                        type: "nvarchar(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    Status = table.Column<string>(
                        type: "nvarchar(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    InAppDispatched = table.Column<bool>(type: "bit", nullable: false),
                    EmailDispatched = table.Column<bool>(type: "bit", nullable: false),
                    UserNotificationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastAttemptAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DispatchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastError = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationDispatches", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDispatches_ScopeTenantId_DispatchKey_TargetUserId",
                schema: "identity",
                table: "NotificationDispatches",
                columns: new[] { "ScopeTenantId", "DispatchKey", "TargetUserId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDispatches_Status_LastAttemptAtUtc",
                schema: "identity",
                table: "NotificationDispatches",
                columns: new[] { "Status", "LastAttemptAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDispatches_TenantId",
                schema: "identity",
                table: "NotificationDispatches",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "NotificationDispatches", schema: "identity");

            migrationBuilder.DropColumn(
                name: "BodyAr",
                schema: "identity",
                table: "UserNotifications"
            );

            migrationBuilder.DropColumn(
                name: "BodyEn",
                schema: "identity",
                table: "UserNotifications"
            );

            migrationBuilder.DropColumn(
                name: "TitleAr",
                schema: "identity",
                table: "UserNotifications"
            );

            migrationBuilder.DropColumn(
                name: "TitleEn",
                schema: "identity",
                table: "UserNotifications"
            );
        }
    }
}
