using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase03_Sprint03_AttendancePolicies_Corrections_And_Reports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "approved_overtime_minutes",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirmed_absence_at",
                schema: "hrms",
                table: "attendance_records",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "confirmed_absence_by_user_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "confirmed_absence_reason",
                schema: "hrms",
                table: "attendance_records",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "early_departure_minutes",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_confirmed_absence",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_early_departure_exceeding_grace",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_early_departure_within_grace",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_late_exceeding_grace",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_late_within_grace",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_overtime_approved",
                schema: "hrms",
                table: "attendance_records",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<int>(
                name: "late_minutes",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<string>(
                name: "overtime_approval_notes",
                schema: "hrms",
                table: "attendance_records",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "overtime_approved_at",
                schema: "hrms",
                table: "attendance_records",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "overtime_approved_by_user_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "recorded_overtime_minutes",
                schema: "hrms",
                table: "attendance_records",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "attendance_record_corrections",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    attendance_record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_check_in_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    previous_check_out_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    new_check_in_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    new_check_out_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    previous_worked_hours = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    new_worked_hours = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    corrected_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    corrected_by_user_name = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attendance_record_corrections", x => x.id);
                    table.ForeignKey(
                        name: "FK_attendance_record_corrections_attendance_records_attendance~",
                        column: x => x.attendance_record_id,
                        principalSchema: "hrms",
                        principalTable: "attendance_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_record_corrections_attendance_record_id",
                schema: "hrms",
                table: "attendance_record_corrections",
                column: "attendance_record_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_record_corrections_tenant_id",
                schema: "hrms",
                table: "attendance_record_corrections",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "attendance_record_corrections", schema: "hrms");

            migrationBuilder.DropColumn(
                name: "approved_overtime_minutes",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "confirmed_absence_at",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "confirmed_absence_by_user_id",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "confirmed_absence_reason",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "early_departure_minutes",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_confirmed_absence",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_early_departure_exceeding_grace",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_early_departure_within_grace",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_late_exceeding_grace",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_late_within_grace",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "is_overtime_approved",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "late_minutes",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "overtime_approval_notes",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "overtime_approved_at",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "overtime_approved_by_user_id",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "recorded_overtime_minutes",
                schema: "hrms",
                table: "attendance_records"
            );
        }
    }
}
