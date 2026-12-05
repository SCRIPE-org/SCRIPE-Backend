using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase03_Sprint03_AttendancePolicies_Corrections_And_Reports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ApprovedOvertimeMinutes",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ConfirmedAbsenceAt",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ConfirmedAbsenceByUserId",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ConfirmedAbsenceReason",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "EarlyDepartureMinutes",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsConfirmedAbsence",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsEarlyDepartureExceedingGrace",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsEarlyDepartureWithinGrace",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsLateExceedingGrace",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsLateWithinGrace",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsOvertimeApproved",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<int>(
                name: "LateMinutes",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.AddColumn<string>(
                name: "OvertimeApprovalNotes",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OvertimeApprovedAt",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "datetimeoffset",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "OvertimeApprovedByUserId",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "RecordedOvertimeMinutes",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "AttendanceRecordCorrections",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceRecordId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    PreviousCheckInTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    PreviousCheckOutTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    NewCheckInTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    NewCheckOutTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    PreviousWorkedHours = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    NewWorkedHours = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CorrectedByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    CorrectedByUserName = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceRecordCorrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceRecordCorrections_AttendanceRecords_AttendanceRecordId",
                        column: x => x.AttendanceRecordId,
                        principalSchema: "hrms",
                        principalTable: "AttendanceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecordCorrections_AttendanceRecordId",
                schema: "hrms",
                table: "AttendanceRecordCorrections",
                column: "AttendanceRecordId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecordCorrections_TenantId",
                schema: "hrms",
                table: "AttendanceRecordCorrections",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceRecordCorrections", schema: "hrms");

            migrationBuilder.DropColumn(
                name: "ApprovedOvertimeMinutes",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "ConfirmedAbsenceAt",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "ConfirmedAbsenceByUserId",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "ConfirmedAbsenceReason",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "EarlyDepartureMinutes",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsConfirmedAbsence",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsEarlyDepartureExceedingGrace",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsEarlyDepartureWithinGrace",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsLateExceedingGrace",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsLateWithinGrace",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "IsOvertimeApproved",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "LateMinutes",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "OvertimeApprovalNotes",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "OvertimeApprovedAt",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "OvertimeApprovedByUserId",
                schema: "hrms",
                table: "AttendanceRecords"
            );

            migrationBuilder.DropColumn(
                name: "RecordedOvertimeMinutes",
                schema: "hrms",
                table: "AttendanceRecords"
            );
        }
    }
}
