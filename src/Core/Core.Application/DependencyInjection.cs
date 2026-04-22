using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application;

/// <summary>
/// Extension methods for registering Core.Application services
/// </summary>
public static class ApplicationServiceExtensions
{
    /// <summary>
    /// Add Core Application services to the DI container
    /// </summary>
    public static IServiceCollection AddCoreApplication(
        this IServiceCollection services,
        params Type[] handlerAssemblyMarkerTypes
    )
    {
        // Register MediatR with specified assemblies
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining(typeof(ApplicationServiceExtensions));

            foreach (var markerType in handlerAssemblyMarkerTypes)
            {
                cfg.RegisterServicesFromAssemblyContaining(markerType);
            }

            // Add pipeline behaviors in order
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));

            cfg.AddOpenBehavior(typeof(CachingBehavior<,>)); // Smart caching
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(FeatureCheckBehavior<,>)); // Edition-based feature gating
            cfg.AddOpenBehavior(typeof(WebhookDispatchBehavior<,>)); // Post-handler webhook dispatch
            // AuditBehavior removed — AuditableEntityInterceptor is the single source of truth
        });

        // Register validators from all specified assemblies
        services.AddValidatorsFromAssemblyContaining(typeof(ApplicationServiceExtensions));
        foreach (var markerType in handlerAssemblyMarkerTypes)
        {
            services.AddValidatorsFromAssemblyContaining(markerType);
        }

        // Register DateTimeProvider
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // Register Webhook Event Registry (singleton — populated by IWebhookEventCatalog implementations)
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();

        // Register Core webhook event catalog (auto-discovered post-build alongside module catalogs)
        services.AddSingleton<IWebhookEventCatalog, CoreWebhookEventCatalog>();

        // Register Domain Event Publisher
        services.AddScoped<Events.IDomainEventPublisher, Events.MediatRDomainEventPublisher>();

        // Register Memory Cache (used by MemoryCacheService fallback)
        services.AddMemoryCache();

        return services;
    }
}

/// <summary>
/// Post-build extension for initializing all webhook event catalogs.
/// Follows the same auto-discovery pattern as <see cref="Core.Infrastructure.Architecture.IModuleRegistration"/>:
/// resolves ALL <see cref="IWebhookEventCatalog"/> implementations from the final DI container
/// and lets each module self-register its events into the shared <see cref="IWebhookEventRegistry"/>.
///
/// This MUST be called after <c>WebApplication.Build()</c> so the singleton registry
/// is resolved from the final container — not from a throwaway intermediate provider.
/// </summary>
public static class WebhookCatalogInitializer
{
    /// <summary>
    /// Discovers and invokes all registered <see cref="IWebhookEventCatalog"/> implementations.
    /// </summary>
    public static void InitializeWebhookEventCatalogs(this IServiceProvider services)
    {
        var registry = services.GetRequiredService<IWebhookEventRegistry>();
        foreach (var catalog in services.GetServices<IWebhookEventCatalog>())
        {
            catalog.Register(registry);
        }
    }
}
