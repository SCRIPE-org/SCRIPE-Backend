using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Plugins.Application.Services;

namespace Plugins.Application;

/// <summary>
/// Registers Plugins application layer services: webhook event catalog and FluentValidation validators.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Registers Plugins module application services into the DI container.</summary>
    /// <param name="services">The service collection to extend.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddPluginsApplication(this IServiceCollection services)
    {
        services.AddSingleton<
            Core.Application.Abstractions.IWebhookEventCatalog,
            PluginsWebhookEventCatalog
        >();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<
            Core.Application.Abstractions.IEntityTypeCatalog,
            PluginsEntityTypeCatalog
        >();
        services.AddScoped<
            Core.Application.Abstractions.IEntityExistenceChecker,
            PluginsEntityExistenceChecker
        >();

        return services;
    }

    /// <summary>Returns the Plugins.Application assembly for AstraFlow handler scanning.</summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
