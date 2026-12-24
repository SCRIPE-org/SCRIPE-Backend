using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddContractingProjectsSitesGpsAndDailyWages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSubjectToSocialInsurance",
                schema: "hrms",
                table: "StaffMembers",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "TradeSpecialty",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkerCategory",
                schema: "hrms",
                table: "StaffMembers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "AnnualTaxableIncome",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EmployeeSocialInsuranceAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EmployerSocialInsuranceAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "IncomeTaxWithholdingAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InsurableWage",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MartyrsFundAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckInAccuracyMeters",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckInDistanceMeters",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckInGeofenceStatus",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckInLatitude",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckInLongitude",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckOutAccuracyMeters",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckOutDistanceMeters",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckOutGeofenceStatus",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckOutLatitude",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CheckOutLongitude",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeviceInfo",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GeofenceOverrideReason",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "hrms",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "hrms_projects",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClientName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ContractReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProjectManagerStaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PlannedEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ActualEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BudgetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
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
                    table.PrimaryKey("PK_hrms_projects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_hrms_projects_StaffMembers_ProjectManagerStaffId",
                        column: x => x.ProjectManagerStaffId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_batches",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TotalPayrollCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAllocatedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalUnallocatedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GeneratedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_project_labour_cost_batches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_PayrollPeriods_PayrollPeriodId",
                        column: x => x.PayrollPeriodId,
                        principalSchema: "hrms",
                        principalTable: "PayrollPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_batches_PayrollRuns_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalSchema: "hrms",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "construction_sites",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OrganizationSiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SiteSupervisorStaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    GeofenceRadiusMeters = table.Column<int>(type: "int", nullable: false),
                    RequireGeofenceCheck = table.Column<bool>(type: "bit", nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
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
                    table.PrimaryKey("PK_construction_sites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_construction_sites_StaffMembers_SiteSupervisorStaffId",
                        column: x => x.SiteSupervisorStaffId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_construction_sites_hrms_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_wage_attendance_entries",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConstructionSiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AttendanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PayableUnits = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    DailyRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    OvertimeUnits = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    OvertimeRate = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_daily_wage_attendance_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_AttendanceRecords_AttendanceRecordId",
                        column: x => x.AttendanceRecordId,
                        principalSchema: "hrms",
                        principalTable: "AttendanceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_PayrollRuns_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalSchema: "hrms",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_construction_sites_ConstructionSiteId",
                        column: x => x.ConstructionSiteId,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_daily_wage_attendance_entries_hrms_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "project_labour_cost_lines",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollEmployeeResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConstructionSiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AllocationBasis = table.Column<int>(type: "int", nullable: false),
                    AllocationRatio = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    WorkDaysOrUnits = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    GrossWageAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployerSocialInsuranceAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAllocatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_project_labour_cost_lines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_PayrollEmployeeResults_PayrollEmployeeResultId",
                        column: x => x.PayrollEmployeeResultId,
                        principalSchema: "hrms",
                        principalTable: "PayrollEmployeeResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_construction_sites_ConstructionSiteId",
                        column: x => x.ConstructionSiteId,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_hrms_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_labour_cost_lines_project_labour_cost_batches_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "hrms",
                        principalTable: "project_labour_cost_batches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "project_staff_assignments",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConstructionSiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleOnProject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    AllocationPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_project_staff_assignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_construction_sites_ConstructionSiteId",
                        column: x => x.ConstructionSiteId,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_project_staff_assignments_hrms_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "ConstructionSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "ConstructionSiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_ProjectId",
                schema: "hrms",
                table: "construction_sites",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_SiteSupervisorStaffId",
                schema: "hrms",
                table: "construction_sites",
                column: "SiteSupervisorStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TenantId",
                schema: "hrms",
                table: "construction_sites",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TenantId_Code",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TenantId_ProjectId",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_construction_sites_TenantId_Status",
                schema: "hrms",
                table: "construction_sites",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_AttendanceRecordId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "AttendanceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_ConstructionSiteId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "ConstructionSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_PayrollRunId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_ProjectId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_StaffMemberId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TenantId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TenantId_PayrollRunId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TenantId", "PayrollRunId" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TenantId_StaffMemberId_WorkDate_ProjectId",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TenantId", "StaffMemberId", "WorkDate", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_wage_attendance_entries_TenantId_Status",
                schema: "hrms",
                table: "daily_wage_attendance_entries",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_BranchId",
                schema: "hrms",
                table: "hrms_projects",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_ProjectManagerStaffId",
                schema: "hrms",
                table: "hrms_projects",
                column: "ProjectManagerStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TenantId",
                schema: "hrms",
                table: "hrms_projects",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TenantId_Code",
                schema: "hrms",
                table: "hrms_projects",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_hrms_projects_TenantId_Status",
                schema: "hrms",
                table: "hrms_projects",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_PayrollPeriodId",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "PayrollPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_PayrollRunId",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TenantId",
                schema: "hrms",
                table: "project_labour_cost_batches",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TenantId_PayrollPeriodId",
                schema: "hrms",
                table: "project_labour_cost_batches",
                columns: new[] { "TenantId", "PayrollPeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_batches_TenantId_PayrollRunId",
                schema: "hrms",
                table: "project_labour_cost_batches",
                columns: new[] { "TenantId", "PayrollRunId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_BatchId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_ConstructionSiteId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "ConstructionSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_PayrollEmployeeResultId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "PayrollEmployeeResultId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_ProjectId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_StaffMemberId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TenantId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TenantId_BatchId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "TenantId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TenantId_ProjectId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_labour_cost_lines_TenantId_StaffMemberId",
                schema: "hrms",
                table: "project_labour_cost_lines",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_ConstructionSiteId",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "ConstructionSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_ProjectId",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_StaffMemberId",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TenantId",
                schema: "hrms",
                table: "project_staff_assignments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TenantId_ConstructionSiteId",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "TenantId", "ConstructionSiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TenantId_ProjectId",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "TenantId", "ProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_project_staff_assignments_TenantId_StaffMemberId",
                schema: "hrms",
                table: "project_staff_assignments",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_construction_sites_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "ConstructionSiteId",
                principalSchema: "hrms",
                principalTable: "construction_sites",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_hrms_projects_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "ProjectId",
                principalSchema: "hrms",
                principalTable: "hrms_projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_construction_sites_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_hrms_projects_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropTable(
                name: "daily_wage_attendance_entries",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_labour_cost_lines",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_staff_assignments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "project_labour_cost_batches",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "construction_sites",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "hrms_projects",
                schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_TenantId_ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_TenantId_ProjectId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "IsSubjectToSocialInsurance",
                schema: "hrms",
                table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "TradeSpecialty",
                schema: "hrms",
                table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "WorkerCategory",
                schema: "hrms",
                table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "AnnualTaxableIncome",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "EmployeeSocialInsuranceAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "EmployerSocialInsuranceAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "IncomeTaxWithholdingAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "InsurableWage",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "MartyrsFundAmount",
                schema: "hrms",
                table: "PayrollEmployeeResults");

            migrationBuilder.DropColumn(
                name: "CheckInAccuracyMeters",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckInDistanceMeters",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckInGeofenceStatus",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckInLatitude",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckInLongitude",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutAccuracyMeters",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutDistanceMeters",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutGeofenceStatus",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutLatitude",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutLongitude",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "ConstructionSiteId",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "DeviceInfo",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "GeofenceOverrideReason",
                schema: "hrms",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "hrms",
                table: "AttendanceRecords");
        }
    }
}
