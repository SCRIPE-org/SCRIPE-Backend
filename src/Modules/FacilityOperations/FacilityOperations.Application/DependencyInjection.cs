using System.Reflection;
using Core.Application.Abstractions;
using FacilityOperations.Application.Authorization;
using FacilityOperations.Application.Services;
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
        // NOTE: All IObjectMappingRule implementations in this assembly (VenueProfileMappingRule,
        // FacilityMappingRule, FacilityResourceProfileMappingRule) are auto-discovered by
        // AddAstraFlowMapper via assembly scanning. Do NOT register them manually here — that
        // declares each mapping pair twice and fails startup with AFD301 (duplicate-pair)
        // diagnostics. Scripe assembly scanning automatically registers mapping rules.

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, FacilityOperationsEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, FacilityOperationsEntityExistenceChecker>();
        services.AddScoped<FacilityOperationalScopeGuard>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
