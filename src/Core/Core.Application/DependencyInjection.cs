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

        // Register Webhook Event Registry (singleton — modules add events at startup)
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();

        // Register Core infrastructure events in the webhook registry
        // (These aren't module-specific — notification, email, audit, webhook.test)
        var coreRegistry = services.BuildServiceProvider().GetRequiredService<IWebhookEventRegistry>();
        coreRegistry.Register("notification.sent", "Notification", "Notification dispatched");
        coreRegistry.Register("email.sent", "Email", "Email successfully delivered");
        coreRegistry.Register("email.failed", "Email", "Email permanently failed");
        coreRegistry.Register("audit.action", "Audit", "Any auditable action occurred");
        coreRegistry.Register("webhook.test", "Webhook", "Test ping dispatched");

        // Register Domain Event Publisher
        services.AddScoped<Events.IDomainEventPublisher, Events.MediatRDomainEventPublisher>();

        // Register Memory Cache (used by MemoryCacheService fallback)
        services.AddMemoryCache();

        return services;
    }
}
