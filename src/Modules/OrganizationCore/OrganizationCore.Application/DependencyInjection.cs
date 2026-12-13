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
        this IServiceCollection services
    )
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Answers IEntityExistenceRegistry lookups and registers entity-type metadata for this module's 6 entity types.
        services.AddSingleton<IEntityTypeCatalog, OrganizationCoreEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, OrganizationCoreEntityExistenceChecker>();

        // Makes organization.team and organization.branch selectable from another module's
        // picker, and resolvable by id so a stored EntityReference can render a name. Scoped, same as
        // the existence checker above and for the same reason -- each holds a repository, which holds
        // the per-request DbContext.
        //
        // Two providers rather than one handling both keys, matching the one-provider-per-target shape
        // of the other four: the two projections differ (a branch carries its TimeZone, a team has no
        // comparable field on the row) and each class's doc comment has to own its own decision. The
        // module's four remaining entity types -- legal-entity, business-unit, site, department -- have
        // no picker asking for them yet, and a provider claiming a key it cannot project would only
        // stop the registry reporting that dependency as genuinely unavailable.
        services.AddScoped<IEntityLookupProvider, OrganizationTeamLookupProvider>();
        services.AddScoped<IEntityLookupProvider, OrganizationBranchLookupProvider>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
