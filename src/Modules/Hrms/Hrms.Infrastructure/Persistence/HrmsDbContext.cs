using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
/// /// Hrms module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class HrmsDbContext : BaseDbContext
{
    public HrmsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Hrms";

    /// <summary>
    /// Dedicated schema for the Hrms module (default: "hrms").
    /// </summary>
    protected override string? Schema => base.Schema ?? "hrms";

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<EmploymentRecord> EmploymentRecords => Set<EmploymentRecord>();
    public DbSet<StaffAssignment> StaffAssignments => Set<StaffAssignment>();
    public DbSet<StaffCompetency> StaffCompetencies => Set<StaffCompetency>();
    public DbSet<Qualification> Qualifications => Set<Qualification>();
    public DbSet<Certification> Certifications => Set<Certification>();
    public DbSet<StaffAvailability> StaffAvailabilities => Set<StaffAvailability>();
    public DbSet<JobDefinition> JobDefinitions => Set<JobDefinition>();
    public DbSet<JobGrade> JobGrades => Set<JobGrade>();
    public DbSet<EmploymentLifecycleChange> EmploymentLifecycleChanges =>
        Set<EmploymentLifecycleChange>();
    public DbSet<EmploymentContract> EmploymentContracts => Set<EmploymentContract>();
    public DbSet<StaffPersonalRecord> StaffPersonalRecords => Set<StaffPersonalRecord>();
    public DbSet<StaffDocument> StaffDocuments => Set<StaffDocument>();
    public DbSet<WorkSchedule> WorkSchedules => Set<WorkSchedule>();
    public DbSet<WorkScheduleDay> WorkScheduleDays => Set<WorkScheduleDay>();
    public DbSet<ShiftTemplate> ShiftTemplates => Set<ShiftTemplate>();
    public DbSet<StaffScheduleAssignment> StaffScheduleAssignments =>
        Set<StaffScheduleAssignment>();
    public DbSet<StaffShiftAssignment> StaffShiftAssignments => Set<StaffShiftAssignment>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceRecordCorrection> AttendanceRecordCorrections =>
        Set<AttendanceRecordCorrection>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveBalanceMovement> LeaveBalanceMovements => Set<LeaveBalanceMovement>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<CompensationRecord> CompensationRecords => Set<CompensationRecord>();
    public DbSet<CompensationComponent> CompensationComponents => Set<CompensationComponent>();
    public DbSet<PayrollPeriod> PayrollPeriods => Set<PayrollPeriod>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollEmployeeResult> PayrollEmployeeResults => Set<PayrollEmployeeResult>();
    public DbSet<PayrollLineItem> PayrollLineItems => Set<PayrollLineItem>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<CandidateInterview> CandidateInterviews => Set<CandidateInterview>();
    public DbSet<CandidateDocument> CandidateDocuments => Set<CandidateDocument>();
    public DbSet<CandidateActivity> CandidateActivities => Set<CandidateActivity>();
    public DbSet<HrmsProject> HrmsProjects => Set<HrmsProject>();
    public DbSet<ConstructionSite> ConstructionSites => Set<ConstructionSite>();
    public DbSet<ProjectStaffAssignment> ProjectStaffAssignments => Set<ProjectStaffAssignment>();
    public DbSet<DailyWageAttendanceEntry> DailyWageAttendanceEntries =>
        Set<DailyWageAttendanceEntry>();
    public DbSet<ProjectLabourCostBatch> ProjectLabourCostBatches => Set<ProjectLabourCostBatch>();
    public DbSet<ProjectLabourCostLine> ProjectLabourCostLines => Set<ProjectLabourCostLine>();
    public DbSet<EmployeeAdvance> EmployeeAdvances => Set<EmployeeAdvance>();
    public DbSet<EmployeeAdvanceRepayment> EmployeeAdvanceRepayments =>
        Set<EmployeeAdvanceRepayment>();
    public DbSet<EmployeePenalty> EmployeePenalties => Set<EmployeePenalty>();
    public DbSet<EmployeeCustody> EmployeeCustody => Set<EmployeeCustody>();
    public DbSet<PayrollBankPaymentBatch> PayrollBankPaymentBatches =>
        Set<PayrollBankPaymentBatch>();
    public DbSet<PayrollBankPaymentItem> PayrollBankPaymentItems => Set<PayrollBankPaymentItem>();
    public DbSet<EndOfServiceSettlement> EndOfServiceSettlements => Set<EndOfServiceSettlement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrmsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
        ApplyProviderSpecificIndexFilters(modelBuilder);
    }

    private void ApplyProviderSpecificIndexFilters(ModelBuilder modelBuilder)
    {
        if (Provider == DatabaseProvider.SqlServer)
        {
            modelBuilder
                .Entity<LeaveBalanceMovement>()
                .HasIndex(e => new { e.TenantId, e.IdempotencyKey })
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL");

            modelBuilder
                .Entity<PayrollBankPaymentBatch>()
                .HasIndex(e => new { e.TenantId, e.PayrollRunId })
                .IsUnique()
                .HasFilter("[Status] <> 3 AND [IsDeleted] = 0");
        }
        else if (Provider == DatabaseProvider.PostgreSql)
        {
            modelBuilder
                .Entity<LeaveBalanceMovement>()
                .HasIndex(e => new { e.TenantId, e.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"idempotency_key\" IS NOT NULL");

            modelBuilder
                .Entity<PayrollBankPaymentBatch>()
                .HasIndex(e => new { e.TenantId, e.PayrollRunId })
                .IsUnique()
                .HasFilter("\"status\" <> 3 AND \"is_deleted\" = false");
        }
        else if (Provider == DatabaseProvider.Oracle)
        {
            // Oracle does not support WHERE filters on unique indexes and treats (Key, NULL)
            // as composite duplicates; keep nullable FK/idempotency unique indexes non-unique in EF model.
            modelBuilder
                .Entity<LeaveBalanceMovement>()
                .HasIndex(e => new { e.TenantId, e.IdempotencyKey })
                .IsUnique(false);

            modelBuilder
                .Entity<Candidate>()
                .HasIndex(e => new { e.TenantId, e.ConvertedStaffMemberId })
                .IsUnique(false);

            modelBuilder
                .Entity<PayrollBankPaymentBatch>()
                .HasIndex(e => new { e.TenantId, e.PayrollRunId })
                .IsUnique(false);
        }
    }
}
