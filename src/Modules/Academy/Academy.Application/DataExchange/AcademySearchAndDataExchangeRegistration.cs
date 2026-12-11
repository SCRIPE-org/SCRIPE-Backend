using Academy.Application.Search;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Application.DataExchange;

/// <summary>
/// Registers Academy's cross-module Search, Entity Catalog, and Intake Duplicate Scorer
/// for wiring by <c>Academy.Application.DependencyInjection</c>.
/// The 5 <c>IEntityDataExchangeProvider</c> implementations are registered in <c>Academy.Infrastructure</c>.
/// </summary>
public static class AcademySearchAndDataExchangeRegistration
{
    /// <summary>
    /// Registers <see cref="AcademyEntityTypeCatalog"/>, <see cref="AcademyEntityExistenceChecker"/>,
    /// <see cref="AcademyEntityLookupProvider"/>, and <see cref="IAcademyIntakeDuplicateService"/>.
    /// </summary>
    public static IServiceCollection AddAcademySearchAndDataExchange(
        this IServiceCollection services
    )
    {
        services.AddSingleton<IEntityTypeCatalog, AcademyEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, AcademyEntityExistenceChecker>();
        services.AddScoped<IEntityLookupProvider, AcademyEntityLookupProvider>();
        services.AddScoped<IAcademyIntakeDuplicateService, AcademyIntakeDuplicateService>();

        return services;
    }
}
