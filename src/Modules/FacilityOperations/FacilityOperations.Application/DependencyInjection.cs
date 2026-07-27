using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace FacilityOperations.Application;

/// <summary>
/// FacilityOperations Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add FacilityOperations Application services.
    /// </summary>
    public static IServiceCollection AddFacilityOperationsApplication(
        this IServiceCollection services)
    {
        services.AddScoped<IObjectMappingRule, Mapping.VenueProfileMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.FacilityMappingRule>();
        services.AddScoped<IObjectMappingRule, Mapping.FacilityResourceProfileMappingRule>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
