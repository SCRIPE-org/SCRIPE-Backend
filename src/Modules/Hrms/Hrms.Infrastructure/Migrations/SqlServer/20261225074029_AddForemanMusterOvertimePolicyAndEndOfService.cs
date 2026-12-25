using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddForemanMusterOvertimePolicyAndEndOfService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SubcontractReference",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubcontractorName",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MusterBatchRef",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubcontractorName",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeCategory",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OvertimeMultiplier",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "end_of_service_settlements",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettlementNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HireDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TerminationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    ServiceYears = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    LastMonthlySalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    GratuityAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UnusedLeaveDays = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    LeaveEncashmentAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UnpaidWagesAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    OutstandingAdvanceDeduction = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UnappliedPenaltyDeduction = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    OtherAdjustments = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetSettlementAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    OutstandingCustodyCount = table.Column<int>(type: "int", nullable: false),
                    CustodyCleared = table.Column<bool>(type: "bit", nullable: false),
                    FinanceCleared = table.Column<bool>(type: "bit", nullable: false),
                    HrCleared = table.Column<bool>(type: "bit", nullable: false),
                    SiteManagerCleared = table.Column<bool>(type: "bit", nullable: false),
                    ClearanceOverrideReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CalculationNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LegalDisclaimer = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_end_of_service_settlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_end_of_service_settlements_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_StaffMemberId",
                schema: "hrms",
                table: "end_of_service_settlements",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TenantId",
                schema: "hrms",
                table: "end_of_service_settlements",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TenantId_SettlementNumber",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "TenantId", "SettlementNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TenantId_StaffMemberId",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_end_of_service_settlements_TenantId_Status",
                schema: "hrms",
                table: "end_of_service_settlements",
                columns: new[] { "TenantId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "end_of_service_settlements",
                schema: "hrms");

            migrationBuilder.DropColumn(
                name: "SubcontractReference",
                schema: "hrms",
                table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "SubcontractorName",
                schema: "hrms",
                table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "MusterBatchRef",
                schema: "hrms",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "SubcontractorName",
                schema: "hrms",
                table: "daily_wage_attendance_entries");

            migrationBuilder.DropColumn(
                name: "OvertimeCategory",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "OvertimeMultiplier",
                schema: "hrms",
                table: "AttendanceRecords");
        }
    }
}
