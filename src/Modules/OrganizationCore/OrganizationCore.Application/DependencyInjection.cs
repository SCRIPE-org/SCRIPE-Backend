using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace OrganizationCore.Application;

/// <summary>
/// OrganizationCore Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add OrganizationCore Application services.
    /// </summary>
    public static IServiceCollection AddOrganizationCoreApplication(
        this IServiceCollection services)
    {

                services.AddScoped<IObjectMappingRule, Mapping.LegalEntityMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.BusinessUnitMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.BranchMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.SiteMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.DepartmentMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.TeamMappingRule>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
