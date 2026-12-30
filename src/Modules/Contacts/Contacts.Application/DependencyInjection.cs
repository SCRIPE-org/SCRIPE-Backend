using System.Reflection;
using Contacts.Application.Services;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Contacts.Application;

/// <summary>
/// Contacts Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Contacts Application services.
    /// </summary>
    public static IServiceCollection AddContactsApplication(this IServiceCollection services)
    {
        // NOTE: All IObjectMappingRule implementations in this assembly are
        // auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register them manually here — that declares each mapping pair
        // twice and fails startup with AFD301 (duplicate-pair) diagnostics.

        // Answers IEntityExistenceRegistry lookups and registers entity-type metadata for this module's 7 entity types.
        services.AddSingleton<IEntityTypeCatalog, ContactsEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, ContactsEntityExistenceChecker>();
        services.AddScoped<IEntityLookupProvider, PersonProfileLookupProvider>();
        services.AddScoped<IEntityLookupProvider, OrganizationProfileLookupProvider>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
