using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddNotificationDispatchAndBilingualContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "body_ar",
                schema: "identity",
                table: "user_notifications",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "body_en",
                schema: "identity",
                table: "user_notifications",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "title_ar",
                schema: "identity",
                table: "user_notifications",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "title_en",
                schema: "identity",
                table: "user_notifications",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "notification_dispatches",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scope_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dispatch_key = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(
                        type: "character varying(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    category = table.Column<string>(
                        type: "character varying(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    in_app_dispatched = table.Column<bool>(type: "boolean", nullable: false),
                    email_dispatched = table.Column<bool>(type: "boolean", nullable: false),
                    user_notification_id = table.Column<Guid>(type: "uuid", nullable: true),
                    attempt_count = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    last_attempt_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    dispatched_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    last_error = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_dispatches", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_notification_dispatches_scope_tenant_id_dispatch_key_target~",
                schema: "identity",
                table: "notification_dispatches",
                columns: new[] { "scope_tenant_id", "dispatch_key", "target_user_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_notification_dispatches_status_last_attempt_at_utc",
                schema: "identity",
                table: "notification_dispatches",
                columns: new[] { "status", "last_attempt_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_notification_dispatches_tenant_id",
                schema: "identity",
                table: "notification_dispatches",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "notification_dispatches", schema: "identity");

            migrationBuilder.DropColumn(
                name: "body_ar",
                schema: "identity",
                table: "user_notifications"
            );

            migrationBuilder.DropColumn(
                name: "body_en",
                schema: "identity",
                table: "user_notifications"
            );

            migrationBuilder.DropColumn(
                name: "title_ar",
                schema: "identity",
                table: "user_notifications"
            );

            migrationBuilder.DropColumn(
                name: "title_en",
                schema: "identity",
                table: "user_notifications"
            );
        }
    }
}
