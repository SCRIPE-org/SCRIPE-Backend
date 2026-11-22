using System.Reflection;
using Marketplace.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Marketplace.Application;

/// <summary>
/// Marketplace Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Marketplace Application services.
    /// </summary>
    public static IServiceCollection AddMarketplaceApplication(this IServiceCollection services)
    {
        // M-13: Register webhook event catalog for Marketplace module events
        services.AddSingleton<
            Core.Application.Abstractions.IWebhookEventCatalog,
            MarketplaceWebhookEventCatalog
        >();

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<
            Core.Application.Abstractions.IEntityTypeCatalog,
            MarketplaceEntityTypeCatalog
        >();
        services.AddScoped<
            Core.Application.Abstractions.IEntityExistenceChecker,
            MarketplaceEntityExistenceChecker
        >();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
