using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddNotificationDispatchAndBilingualContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BODY_AR",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "BODY_EN",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TITLE_AR",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TITLE_EN",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "NOTIFICATION_DISPATCHES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISPATCH_KEY = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TARGET_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_TYPE = table.Column<string>(
                        type: "NVARCHAR2(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    CATEGORY = table.Column<string>(
                        type: "NVARCHAR2(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(24)",
                        maxLength: 24,
                        nullable: false
                    ),
                    IN_APP_DISPATCHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EMAIL_DISPATCHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    USER_NOTIFICATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTEMPT_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LAST_ATTEMPT_AT_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    DISPATCHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LAST_ERROR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATION_DISPATCHES", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_SCOPE_TENANT_ID_DISPATCH_KEY_TARGET_USER_ID",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                columns: new[] { "SCOPE_TENANT_ID", "DISPATCH_KEY", "TARGET_USER_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_STATUS_LAST_ATTEMPT_AT_UTC",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                columns: new[] { "STATUS", "LAST_ATTEMPT_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATION_DISPATCHES_TENANT_ID",
                schema: "IDENTITY",
                table: "NOTIFICATION_DISPATCHES",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "NOTIFICATION_DISPATCHES", schema: "IDENTITY");

            migrationBuilder.DropColumn(
                name: "BODY_AR",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS"
            );

            migrationBuilder.DropColumn(
                name: "BODY_EN",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS"
            );

            migrationBuilder.DropColumn(
                name: "TITLE_AR",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS"
            );

            migrationBuilder.DropColumn(
                name: "TITLE_EN",
                schema: "IDENTITY",
                table: "USER_NOTIFICATIONS"
            );
        }
    }
}
