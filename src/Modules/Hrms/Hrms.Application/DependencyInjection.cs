using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddScoped<IObjectMappingRule, Mapping.StaffMemberMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.EmploymentRecordMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.StaffAssignmentMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.StaffCompetencyMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.QualificationMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.CertificationMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.StaffAvailabilityMappingRule>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
