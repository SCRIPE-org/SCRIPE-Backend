using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase04_Sprint03_ScheduleAware_Leaves_And_AttendanceOverlay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "LeaveRequestId"
            );

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_LeaveRequests_LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "LeaveRequestId",
                principalSchema: "hrms",
                principalTable: "LeaveRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_LeaveRequests_LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "LeaveRequestId",
                schema: "hrms",
                table: "AttendanceRecords"
            );
        }
    }
}
