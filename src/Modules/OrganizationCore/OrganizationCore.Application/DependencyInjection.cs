using System.Reflection;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using OrganizationCore.Application.Services;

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
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Answers IEntityExistenceRegistry lookups for this module's 6 entity types
        // (see CoreEntityTypeCatalog for the registered keys).
        services.AddScoped<IEntityExistenceChecker, OrganizationCoreEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
