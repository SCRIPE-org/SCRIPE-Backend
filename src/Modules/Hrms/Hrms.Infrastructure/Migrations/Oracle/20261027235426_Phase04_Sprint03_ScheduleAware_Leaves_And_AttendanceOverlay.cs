using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Phase04_Sprint03_ScheduleAware_Leaves_And_AttendanceOverlay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ATTENDANCE_RECORDS_LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "LEAVE_REQUEST_ID"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_ATTENDANCE_RECORDS_LEAVE_REQUESTS_LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS",
                column: "LEAVE_REQUEST_ID",
                principalSchema: "HRMS",
                principalTable: "LEAVE_REQUESTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ATTENDANCE_RECORDS_LEAVE_REQUESTS_LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropIndex(
                name: "IX_ATTENDANCE_RECORDS_LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );

            migrationBuilder.DropColumn(
                name: "LEAVE_REQUEST_ID",
                schema: "HRMS",
                table: "ATTENDANCE_RECORDS"
            );
        }
    }
}
