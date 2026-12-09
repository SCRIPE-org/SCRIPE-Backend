using System.Reflection;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Services;
using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application;

/// <summary>
/// CatalogPricing Application layer DI registration.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CatalogPricing Application services.
    /// </summary>
    public static IServiceCollection AddCatalogPricingApplication(this IServiceCollection services)
    {
        services.AddScoped<PriceSnapshotCaptureService>();
        services.AddScoped<IPriceSnapshotCaptureService>(sp =>
            sp.GetRequiredService<PriceSnapshotCaptureService>()
        );
        services.AddScoped<IPriceSnapshotFinanceReader>(sp =>
            sp.GetRequiredService<PriceSnapshotCaptureService>()
        );
        services.AddScoped<CatalogPricingOperationalScopeGuard>();
        services.AddSingleton<IEntityTypeCatalog, CatalogPricingEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, CatalogPricingEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for AstraFlow mediator registration.
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
