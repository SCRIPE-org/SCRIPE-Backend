using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    public partial class Sprint8_SessionLifecycleNotifications : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SessionNotificationDispatches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NOTIFICATION_TYPE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    TARGET_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCHEDULE_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DISPATCHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RECIPIENT_ROLE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    LOCALE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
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
                    table.PrimaryKey("PK_SessionNotificationDispatches", x => x.ID);
                }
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

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SessionNotificationDispatches", schema: "ACADEMY");
        }
    }
}
