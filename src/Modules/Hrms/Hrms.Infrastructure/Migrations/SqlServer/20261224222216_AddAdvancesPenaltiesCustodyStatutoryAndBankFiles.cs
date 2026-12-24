using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAdvancesPenaltiesCustodyStatutoryAndBankFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BankAccountHolderName",
                schema: "hrms",
                table: "StaffPersonalRecords",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankBranchCode",
                schema: "hrms",
                table: "StaffPersonalRecords",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentChannel",
                schema: "hrms",
                table: "StaffPersonalRecords",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "employee_advances",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdvanceNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrincipalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    InstallmentCount = table.Column<int>(type: "int", nullable: false),
                    InstallmentAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RepaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RemainingBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FirstDeductionYear = table.Column<int>(type: "int", nullable: false),
                    FirstDeductionMonth = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DisbursedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DisbursementReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    DisbursementMethod = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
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
                    table.PrimaryKey("PK_employee_advances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_employee_advances_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_custody",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustodyNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConstructionSiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssetCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AssetName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AssetCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SerialNumber = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EstimatedValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IssuedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpectedReturnDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ConditionAtIssue = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ReturnedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ConditionAtReturn = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    ReturnNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_employee_custody", x => x.Id);
                    table.ForeignKey(
                        name: "FK_employee_custody_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_employee_custody_construction_sites_ConstructionSiteId",
                        column: x => x.ConstructionSiteId,
                        principalSchema: "hrms",
                        principalTable: "construction_sites",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_custody_hrms_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "hrms",
                        principalTable: "hrms_projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "employee_penalties",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PenaltyNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IncidentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PenaltyType = table.Column<int>(type: "int", nullable: false),
                    DaysDeducted = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PolicyReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ApplyYear = table.Column<int>(type: "int", nullable: false),
                    ApplyMonth = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_employee_penalties", x => x.Id);
                    table.ForeignKey(
                        name: "FK_employee_penalties_PayrollRuns_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalSchema: "hrms",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_penalties_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payroll_bank_payment_batches",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayrollPeriodId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Format = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TotalEmployeesCount = table.Column<int>(type: "int", nullable: false),
                    EligibleCount = table.Column<int>(type: "int", nullable: false),
                    ExcludedCount = table.Column<int>(type: "int", nullable: false),
                    TotalNetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GeneratedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DownloadCount = table.Column<int>(type: "int", nullable: false),
                    LastDownloadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_batches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_PayrollPeriods_PayrollPeriodId",
                        column: x => x.PayrollPeriodId,
                        principalSchema: "hrms",
                        principalTable: "PayrollPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_batches_PayrollRuns_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalSchema: "hrms",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "employee_advance_repayments",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmployeeAdvanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstallmentNumber = table.Column<int>(type: "int", nullable: false),
                    DueYear = table.Column<int>(type: "int", nullable: false),
                    DueMonth = table.Column<int>(type: "int", nullable: false),
                    ScheduledAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PayrollRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaidAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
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
                    table.PrimaryKey("PK_employee_advance_repayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_PayrollRuns_PayrollRunId",
                        column: x => x.PayrollRunId,
                        principalSchema: "hrms",
                        principalTable: "PayrollRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_employee_advance_repayments_employee_advances_EmployeeAdvanceId",
                        column: x => x.EmployeeAdvanceId,
                        principalSchema: "hrms",
                        principalTable: "employee_advances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "payroll_bank_payment_items",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    PaymentChannel = table.Column<int>(type: "int", nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    BankBranchCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    MaskedAccountNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    MaskedIban = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    AccountHolderName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NetPayableAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ValidationStatus = table.Column<int>(type: "int", nullable: false),
                    ValidationMessage = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_payroll_bank_payment_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payroll_bank_payment_items_payroll_bank_payment_batches_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "hrms",
                        principalTable: "payroll_bank_payment_batches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_EmployeeAdvanceId",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "EmployeeAdvanceId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_PayrollRunId",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TenantId",
                schema: "hrms",
                table: "employee_advance_repayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TenantId_DueYear_DueMonth_Status",
                schema: "hrms",
                table: "employee_advance_repayments",
                columns: new[] { "TenantId", "DueYear", "DueMonth", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advance_repayments_TenantId_EmployeeAdvanceId_InstallmentNumber",
                schema: "hrms",
                table: "employee_advance_repayments",
                columns: new[] { "TenantId", "EmployeeAdvanceId", "InstallmentNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_StaffMemberId",
                schema: "hrms",
                table: "employee_advances",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TenantId",
                schema: "hrms",
                table: "employee_advances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TenantId_AdvanceNumber",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "TenantId", "AdvanceNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TenantId_StaffMemberId",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_advances_TenantId_Status",
                schema: "hrms",
                table: "employee_advances",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_ConstructionSiteId",
                schema: "hrms",
                table: "employee_custody",
                column: "ConstructionSiteId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_ProjectId",
                schema: "hrms",
                table: "employee_custody",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_StaffMemberId",
                schema: "hrms",
                table: "employee_custody",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TenantId",
                schema: "hrms",
                table: "employee_custody",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TenantId_CustodyNumber",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "TenantId", "CustodyNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TenantId_StaffMemberId",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_custody_TenantId_Status",
                schema: "hrms",
                table: "employee_custody",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_PayrollRunId",
                schema: "hrms",
                table: "employee_penalties",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_StaffMemberId",
                schema: "hrms",
                table: "employee_penalties",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TenantId",
                schema: "hrms",
                table: "employee_penalties",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TenantId_ApplyYear_ApplyMonth_Status",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "TenantId", "ApplyYear", "ApplyMonth", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TenantId_PenaltyNumber",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "TenantId", "PenaltyNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_employee_penalties_TenantId_StaffMemberId",
                schema: "hrms",
                table: "employee_penalties",
                columns: new[] { "TenantId", "StaffMemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_PayrollPeriodId",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "PayrollPeriodId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_PayrollRunId",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "PayrollRunId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TenantId",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TenantId_BatchNumber",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                columns: new[] { "TenantId", "BatchNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_batches_TenantId_PayrollRunId",
                schema: "hrms",
                table: "payroll_bank_payment_batches",
                columns: new[] { "TenantId", "PayrollRunId" },
                unique: true,
                filter: "[Status] <> 3 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_BatchId",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_StaffMemberId",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "StaffMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_TenantId",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_payroll_bank_payment_items_TenantId_BatchId",
                schema: "hrms",
                table: "payroll_bank_payment_items",
                columns: new[] { "TenantId", "BatchId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "employee_advance_repayments",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_custody",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_penalties",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_items",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "employee_advances",
                schema: "hrms");

            migrationBuilder.DropTable(
                name: "payroll_bank_payment_batches",
                schema: "hrms");

            migrationBuilder.DropColumn(
                name: "BankAccountHolderName",
                schema: "hrms",
                table: "StaffPersonalRecords");

            migrationBuilder.DropColumn(
                name: "BankBranchCode",
                schema: "hrms",
                table: "StaffPersonalRecords");

            migrationBuilder.DropColumn(
                name: "PaymentChannel",
                schema: "hrms",
                table: "StaffPersonalRecords");
        }
    }
}
