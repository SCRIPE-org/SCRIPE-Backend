using System.Reflection;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using WorkManagement.Application.Services;

namespace WorkManagement.Application;

/// <summary>
/// WorkManagement Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add WorkManagement Application services.
    /// </summary>
    public static IServiceCollection AddWorkManagementApplication(
        this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, WorkManagementEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, WorkManagementEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
