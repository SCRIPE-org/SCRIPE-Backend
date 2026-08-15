using System.Reflection;
using AstraFlow.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application;

/// <summary>
/// CatalogPricing Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add CatalogPricing Application services.
    /// </summary>
    public static IServiceCollection AddCatalogPricingApplication(
        this IServiceCollection services)
    {

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
