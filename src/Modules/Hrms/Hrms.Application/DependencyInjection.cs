using System.Reflection;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Hrms.Application.Services;

namespace Hrms.Application;

/// <summary>
/// Hrms Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Hrms Application services.
    /// </summary>
    public static IServiceCollection AddHrmsApplication(
        this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Answers IEntityExistenceRegistry lookups for this module's 7 entity types
        // (see CoreEntityTypeCatalog for the registered keys).
        services.AddScoped<IEntityExistenceChecker, HrmsEntityExistenceChecker>();
        services.AddScoped<IEntityLookupProvider, HrmsStaffLookupProvider>();

        // Egypt Labour Law 14/2025 Annual Leave Entitlement Calculator
        services.AddSingleton<IEgyptAnnualLeaveCalculator, EgyptAnnualLeaveCalculator>();

        // Phase 04 Sprint 03 - Schedule-Aware Leave Working Days Calculator
        services.AddScoped<IScheduleAwareLeaveCalculator, ScheduleAwareLeaveCalculator>();

        // Phase 06 Sprint 01 - Payroll Gross Earnings Calculator
        services.AddSingleton<IGrossEarningsCalculator, GrossEarningsCalculator>();

        // Phase 06 Sprint 02 - Egyptian Statutory Tax & Insurance Calculator
        services.AddSingleton<IEgyptianStatutoryCalculator, EgyptianStatutoryCalculator>();

        // Shared Staff Creation Orchestrator (reused by Quick Add & Recruitment Conversion)
        services.AddScoped<IStaffMemberCreationService, StaffMemberCreationService>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
