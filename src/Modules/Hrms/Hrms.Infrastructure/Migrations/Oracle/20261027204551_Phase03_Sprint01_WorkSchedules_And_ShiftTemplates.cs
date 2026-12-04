using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase03_Sprint01_WorkSchedules_And_ShiftTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SHIFT_TEMPLATES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    START_TIME = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: false
                    ),
                    END_TIME = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: false
                    ),
                    IS_OVERNIGHT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    BREAK_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DURATION_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    GRACE_LATE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_EARLY_DEPARTURE_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_SHIFT_TEMPLATES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "WORK_SCHEDULES",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    WEEKLY_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    GRACE_LATE_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACE_EARLY_DEPARTURE_MINUTES = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_WORK_SCHEDULES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "WORK_SCHEDULE_DAYS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    WORK_SCHEDULE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DAY_OF_WEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_WORKING_DAY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    START_TIME = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: true
                    ),
                    END_TIME = table.Column<TimeSpan>(
                        type: "INTERVAL DAY(8) TO SECOND(7)",
                        nullable: true
                    ),
                    BREAK_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPECTED_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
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
                    table.PrimaryKey("PK_WORK_SCHEDULE_DAYS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_WORK_SCHEDULE_DAYS_WORK_SCHEDULES_WORK_SCHEDULE_ID",
                        column: x => x.WORK_SCHEDULE_ID,
                        principalSchema: "HRMS",
                        principalTable: "WORK_SCHEDULES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_SHIFT_TEMPLATES_TENANT_ID",
                schema: "HRMS",
                table: "SHIFT_TEMPLATES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SHIFT_TEMPLATES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "SHIFT_TEMPLATES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_TENANT_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_TENANT_ID_WORK_SCHEDULE_ID_DAY_OF_WEEK",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                columns: new[] { "TENANT_ID", "WORK_SCHEDULE_ID", "DAY_OF_WEEK" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULE_DAYS_WORK_SCHEDULE_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULE_DAYS",
                column: "WORK_SCHEDULE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULES_TENANT_ID",
                schema: "HRMS",
                table: "WORK_SCHEDULES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_WORK_SCHEDULES_TENANT_ID_CODE",
                schema: "HRMS",
                table: "WORK_SCHEDULES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "SHIFT_TEMPLATES", schema: "HRMS");

            migrationBuilder.DropTable(name: "WORK_SCHEDULE_DAYS", schema: "HRMS");

            migrationBuilder.DropTable(name: "WORK_SCHEDULES", schema: "HRMS");
        }
    }
}
