using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase03_Sprint02_ScheduleAssignments_And_Attendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ATTENDANCE_RECORDS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    CHECK_IN_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    CHECK_OUT_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    TOTAL_WORKED_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    SOURCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SHIFT_TEMPLATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIMEZONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    EXTERNAL_ROW_KEY = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    IS_MANUALLY_CORRECTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ATTENDANCE_RECORDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_SHIFT_TEMPLATES_SHIFT_TEMPLATE_ID",
                        column: x => x.SHIFT_TEMPLATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "SHIFT_TEMPLATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORDS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_SCHEDULE_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EFFECTIVE_START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    EFFECTIVE_END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_SCHEDULE_ASSIGNMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_STAFF_SCHEDULE_ASSIGNMENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_STAFF_SCHEDULE_ASSIGNMENTS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "STAFF_SHIFT_ASSIGNMENTS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SHIFT_TEMPLATE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    CUSTOM_START_TIME = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    CUSTOM_END_TIME = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_STAFF_SHIFT_ASSIGNMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_STAFF_SHIFT_ASSIGNMENTS_SHIFT_TEMPLATES_SHIFT_TEMPLATE_ID",
                        column: x => x.SHIFT_TEMPLATE_ID,
                        principalSchema: "HRMS",
                        principalTable: "SHIFT_TEMPLATES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_STAFF_SHIFT_ASSIGNMENTS_STAFF_MEMBERS_STAFF_MEMBER_ID",
                        column: x => x.STAFF_MEMBER_ID,
                        principalSchema: "HRMS",
                        principalTable: "STAFF_MEMBERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_SHIFT_TEMPLATE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "SHIFT_TEMPLATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_DATE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_TENANT_ID_STAFF_MEMBER_ID_DATE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DATE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "WORK_SCHEDULE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID_EFFECTIVE_START_DATE",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "EFFECTIVE_START_DATE" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SCHEDULE_ASSIGNMENTS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "STAFF_SCHEDULE_ASSIGNMENTS",
                column: "WORK_SCHEDULE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_SHIFT_TEMPLATE_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "SHIFT_TEMPLATE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_STAFF_MEMBER_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "STAFF_MEMBER_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_TENANT_ID",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_STAFF_SHIFT_ASSIGNMENTS_TENANT_ID_STAFF_MEMBER_ID_DATE",
                schema: "HRMS",
                table: "STAFF_SHIFT_ASSIGNMENTS",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "DATE" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ATTENDANCE_RECORDS", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_SCHEDULE_ASSIGNMENTS", schema: "HRMS");

            migrationBuilder.DropTable(name: "STAFF_SHIFT_ASSIGNMENTS", schema: "HRMS");
        }
    }
}
