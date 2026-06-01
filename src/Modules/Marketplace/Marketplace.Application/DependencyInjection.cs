using System.Reflection;
using AstraFlow.Mapper;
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
    public static IServiceCollection AddMarketplaceApplication(
        this IServiceCollection services)
    {
        // M-13: Register webhook event catalog for Marketplace module events
        services.AddSingleton<Core.Application.Abstractions.IWebhookEventCatalog, MarketplaceWebhookEventCatalog>();

        return services;
    }

    /// <summary>
    /// Get assembly for SCRIPE mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
