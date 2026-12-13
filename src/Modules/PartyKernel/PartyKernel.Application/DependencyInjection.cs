using System.Reflection;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using PartyKernel.Application.Services;

namespace PartyKernel.Application;

/// <summary>
/// PartyKernel Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add PartyKernel Application services.
    /// </summary>
    public static IServiceCollection AddPartyKernelApplication(this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Answers IEntityExistenceRegistry lookups and registers entity-type metadata for this module's 7 entity types.
        services.AddSingleton<IEntityTypeCatalog, PartyKernelEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, PartyKernelEntityExistenceChecker>();
        services.AddScoped<IEntityLookupProvider, PartyPersonLookupProvider>();
        services.AddScoped<IEntityLookupProvider, PartyOrganizationLookupProvider>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
