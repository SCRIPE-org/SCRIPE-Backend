using Academy.Application.Search;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Application.DataExchange;

/// <summary>
/// Registers Academy's cross-module Search, Entity Catalog, Intake Duplicate Scorer,
/// and all 5 Data Exchange providers for wiring by <c>Academy.Application.DependencyInjection</c>.
/// </summary>
public static class AcademySearchAndDataExchangeRegistration
{
    /// <summary>
    /// Registers <see cref="AcademyEntityTypeCatalog"/>, <see cref="AcademyEntityExistenceChecker"/>,
    /// <see cref="AcademyEntityLookupProvider"/>, <see cref="IAcademyIntakeDuplicateService"/>,
    /// and the 5 Academy <see cref="IEntityDataExchangeProvider"/> implementations.
    /// </summary>
    public static IServiceCollection AddAcademySearchAndDataExchange(
        this IServiceCollection services
    )
    {
        services.AddSingleton<IEntityTypeCatalog, AcademyEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, AcademyEntityExistenceChecker>();
        services.AddScoped<IEntityLookupProvider, AcademyEntityLookupProvider>();
        services.AddScoped<IAcademyIntakeDuplicateService, AcademyIntakeDuplicateService>();

        services.AddScoped<IEntityDataExchangeProvider, AcademyAthleteDataExchangeProvider>();
        services.AddScoped<IEntityDataExchangeProvider, AcademyGroupDataExchangeProvider>();
        services.AddScoped<
            IEntityDataExchangeProvider,
            AcademyGroupMembershipDataExchangeProvider
        >();
        services.AddScoped<
            IEntityDataExchangeProvider,
            AcademySessionAttendanceDataExchangeProvider
        >();
        services.AddScoped<
            IEntityDataExchangeProvider,
            AcademyFeesReceivableDataExchangeProvider
        >();

        return services;
    }
}
