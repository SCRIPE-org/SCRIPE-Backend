using System.Reflection;
using Core.Application.Abstractions;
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
        // diagnostics. Found the hard way: `scripe new-module`/`new-feature` generate this
        // redundant explicit registration by default (another CO-02/C-02-class generator defect —
        // see Wave 2B Risk Register), matching neither Hrms's nor any other already-shipped
        // module's convention.

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, FacilityOperationsEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, FacilityOperationsEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
