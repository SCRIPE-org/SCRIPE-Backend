using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase04_Sprint02_LeaveRequests_And_Decisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LEAVE_REQUESTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAVE_TYPE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    TOTAL_DAYS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    ATTACHMENT_MEDIA_ID = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    ATTACHMENT_FILE_NAME = table.Column<string>(
                        type: "VARCHAR2(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    DECISION_BY_USER_ID = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    DECISION_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DECISION_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CANCELLATION_REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CANCELLED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLED_BY_USER_ID = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: true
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
                    table.PrimaryKey("PK_LEAVE_REQUESTS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID_STAFF_MEMBER_ID_START_DATE_END_DATE",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "START_DATE", "END_DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAVE_REQUESTS_TENANT_ID_STAFF_MEMBER_ID_STATUS",
                schema: "HRMS",
                table: "LEAVE_REQUESTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "LEAVE_REQUESTS", schema: "HRMS");
        }
    }
}
