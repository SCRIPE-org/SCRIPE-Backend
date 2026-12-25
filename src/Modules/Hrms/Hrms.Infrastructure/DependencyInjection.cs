using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Seeding;
using Core.Application.DataExchange;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Hrms.Application;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.BackgroundJobs;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Hrms.Infrastructure.Providers;
using Hrms.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hrms.Infrastructure;

/// <summary>
/// Hrms module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Hrms module services
    /// </summary>
    public static IServiceCollection AddHrmsModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Register Application services (mapping rules)
        services.AddHrmsApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            HrmsDbContext,
            SqlServerHrmsDbContext,
            OracleHrmsDbContext,
            PostgreSqlHrmsDbContext
        >(configuration, "Hrms");

        // Register Hrms context in the outbox processing registry
        services.AddOutboxProcessing<HrmsDbContext>();

        // Register Hrms context for durable idempotency receipts
        services.AddModuleReceiptContext<HrmsDbContext>("Hrms");

        // Register UnitOfWork for Hrms context
        services.AddScoped<IHrmsUnitOfWork, HrmsUnitOfWork>();

        // Register repositories
        services.AddScoped<IStaffMemberRepository, StaffMemberRepository>();

        // Cross-module read contract (D-12/D-25): mandatory, no permissive no-op default.
        services.AddScoped<IStaffReader, StaffReader>();
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<IPersonnelDirectorySource, HrmsPersonnelDirectoryReader>()
        );
        services.AddScoped<IEmploymentRecordRepository, EmploymentRecordRepository>();
        services.AddScoped<IStaffAssignmentRepository, StaffAssignmentRepository>();
        services.AddScoped<IStaffCompetencyRepository, StaffCompetencyRepository>();
        services.AddScoped<IQualificationRepository, QualificationRepository>();
        services.AddScoped<ICertificationRepository, CertificationRepository>();
        services.AddScoped<IStaffAvailabilityRepository, StaffAvailabilityRepository>();
        services.AddScoped<IJobDefinitionRepository, JobDefinitionRepository>();
        services.AddScoped<IJobGradeRepository, JobGradeRepository>();
        services.AddScoped<
            IEmploymentLifecycleChangeRepository,
            EmploymentLifecycleChangeRepository
        >();
        services.AddScoped<IEmploymentContractRepository, EmploymentContractRepository>();
        services.AddScoped<IStaffPersonalRecordRepository, StaffPersonalRecordRepository>();
        services.AddScoped<IStaffDocumentRepository, StaffDocumentRepository>();
        services.AddScoped<IWorkScheduleRepository, WorkScheduleRepository>();
        services.AddScoped<IShiftTemplateRepository, ShiftTemplateRepository>();
        services.AddScoped<IStaffScheduleAssignmentRepository, StaffScheduleAssignmentRepository>();
        services.AddScoped<IStaffShiftAssignmentRepository, StaffShiftAssignmentRepository>();
        services.AddScoped<IAttendanceRecordRepository, AttendanceRecordRepository>();
        services.AddScoped<
            IAttendanceRecordCorrectionRepository,
            AttendanceRecordCorrectionRepository
        >();
        services.AddScoped<ILeaveTypeRepository, LeaveTypeRepository>();
        services.AddScoped<IPublicHolidayRepository, PublicHolidayRepository>();
        services.AddScoped<ILeaveBalanceRepository, LeaveBalanceRepository>();
        services.AddScoped<ILeaveBalanceMovementRepository, LeaveBalanceMovementRepository>();
        services.AddScoped<ILeaveRequestRepository, LeaveRequestRepository>();
        services.AddScoped<ICompensationRecordRepository, CompensationRecordRepository>();
        services.AddScoped<ICompensationComponentRepository, CompensationComponentRepository>();
        services.AddScoped<IHrmsOverviewRepository, HrmsOverviewRepository>();
        services.AddScoped<IPayrollPeriodRepository, PayrollPeriodRepository>();
        services.AddScoped<IPayrollRunRepository, PayrollRunRepository>();
        services.AddScoped<ICandidateRepository, CandidateRepository>();
        services.AddScoped<IHrmsProjectRepository, HrmsProjectRepository>();
        services.AddScoped<IConstructionSiteRepository, ConstructionSiteRepository>();
        services.AddScoped<IProjectStaffAssignmentRepository, ProjectStaffAssignmentRepository>();
        services.AddScoped<IDailyWageAttendanceEntryRepository, DailyWageAttendanceEntryRepository>();
        services.AddScoped<IProjectLabourCostRepository, ProjectLabourCostRepository>();
        services.AddScoped<IEmployeeAdvanceRepository, EmployeeAdvanceRepository>();
        services.AddScoped<IEmployeePenaltyRepository, EmployeePenaltyRepository>();
        services.AddScoped<IEmployeeCustodyRepository, EmployeeCustodyRepository>();
        services.AddScoped<IPayrollBankPaymentRepository, PayrollBankPaymentRepository>();
        services.AddScoped<IEndOfServiceSettlementRepository, EndOfServiceSettlementRepository>();
        services.AddScoped<StatutoryAndBankExportService>();

        // Register soft-delete cleanup background job (IAutoRegisteredJob — auto-discovered by all providers)
        services.AddScoped<HrmsSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<HrmsSoftDeleteCleanupJob>()
        );

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new HrmsModuleRegistration());

        // Register module seeder for CLI seed command (scripe db seed)
        services.AddSingleton<IModuleSeeder, HrmsModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.HrmsDevDataSeeder>();

        // Register permission + menu providers (auto-discovered by DatabaseSeeder at startup)
        // The DatabaseSeeder calls GetServices<IModulePermissionProvider>() and
        // GetServices<IModuleMenuProvider>() — no manual edits to PermissionSeeder.cs needed.
        services.AddSingleton<IModulePermissionProvider, HrmsPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, HrmsMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, HrmsFeatureProvider>();

        // Register Data Exchange providers & batch preview service (hrms.attendance, hrms.staff-members)
        services.AddScoped<IEntityDataExchangeProvider, HrmsAttendanceDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, HrmsStaffMemberDataExchangeProvider>();
        services.AddScoped<IHrmsAttendanceBatchPreviewService, HrmsAttendanceBatchPreviewService>();

        return services;
    }
}

/// <summary>
/// Hrms module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class HrmsModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Hrms", "/api/v1/hrms", "1.0");
    }
}
