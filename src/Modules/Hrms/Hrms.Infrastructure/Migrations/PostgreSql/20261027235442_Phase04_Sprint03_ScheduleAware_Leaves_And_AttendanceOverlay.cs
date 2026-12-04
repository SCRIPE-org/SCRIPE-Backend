using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase04_Sprint03_ScheduleAware_Leaves_And_AttendanceOverlay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "leave_request_id",
                schema: "hrms",
                table: "attendance_records",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_leave_request_id",
                schema: "hrms",
                table: "attendance_records",
                column: "leave_request_id"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_attendance_records_leave_requests_leave_request_id",
                schema: "hrms",
                table: "attendance_records",
                column: "leave_request_id",
                principalSchema: "hrms",
                principalTable: "leave_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_attendance_records_leave_requests_leave_request_id",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropIndex(
                name: "IX_attendance_records_leave_request_id",
                schema: "hrms",
                table: "attendance_records"
            );

            migrationBuilder.DropColumn(
                name: "leave_request_id",
                schema: "hrms",
                table: "attendance_records"
            );
        }
    }
}
