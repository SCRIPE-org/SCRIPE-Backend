using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase03_Sprint03_AttendancePolicies_Corrections_And_Reports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "APPROVED_OVERTIME_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CONFIRMED_ABSENCE_AT",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "CONFIRMED_ABSENCE_BY_USER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "CONFIRMED_ABSENCE_REASON",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "EARLY_DEPARTURE_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_CONFIRMED_ABSENCE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_EARLY_DEPARTURE_EXCEEDING_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_EARLY_DEPARTURE_WITHIN_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_LATE_EXCEEDING_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_LATE_WITHIN_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_OVERTIME_APPROVED",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<int>(
                name: "LATE_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<string>(
                name: "OVERTIME_APPROVAL_NOTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OVERTIME_APPROVED_AT",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "OVERTIME_APPROVED_BY_USER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RECORDED_OVERTIME_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "ATTENDANCE_RECORD_CORRECTIONS",
                schema: "HRMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATTENDANCE_RECORD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUS_CHECK_IN_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    PREVIOUS_CHECK_OUT_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    NEW_CHECK_IN_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    NEW_CHECK_OUT_TIME = table.Column<DateTimeOffset>(
                        type: "TIMESTAMP(7) WITH TIME ZONE",
                        nullable: true
                    ),
                    PREVIOUS_WORKED_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    NEW_WORKED_HOURS = table.Column<decimal>(
                        type: "DECIMAL(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CORRECTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CORRECTED_BY_USER_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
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
                    table.PrimaryKey("PK_ATTENDANCE_RECORD_CORRECTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ATTENDANCE_RECORD_CORRECTIONS_ATTENDANCE_RECORDS_ATTENDANCE_RECORD_ID",
                        column: x => x.ATTENDANCE_RECORD_ID,
                        principalSchema: "HRMS",
                        principalTable: "ATTENDANCE_RECORDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORD_CORRECTIONS_ATTENDANCE_RECORD_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORD_CORRECTIONS",
                column: "ATTENDANCE_RECORD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORD_CORRECTIONS_TENANT_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORD_CORRECTIONS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ATTENDANCE_RECORD_CORRECTIONS", schema: "HRMS");

            migrationBuilder.DropColumn(
                name: "APPROVED_OVERTIME_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "CONFIRMED_ABSENCE_AT",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "CONFIRMED_ABSENCE_BY_USER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "CONFIRMED_ABSENCE_REASON",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "EARLY_DEPARTURE_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_CONFIRMED_ABSENCE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_EARLY_DEPARTURE_EXCEEDING_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_EARLY_DEPARTURE_WITHIN_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_LATE_EXCEEDING_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_LATE_WITHIN_GRACE",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "IS_OVERTIME_APPROVED",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "LATE_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "OVERTIME_APPROVAL_NOTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "OVERTIME_APPROVED_AT",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "OVERTIME_APPROVED_BY_USER_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "RECORDED_OVERTIME_MINUTES",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );
        }
    }
}
