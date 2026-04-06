using Core.Application.Abstractions;
using Core.Application.Behaviors;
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
            cfg.AddOpenBehavior(typeof(TracingBehavior<,>)); // OpenTelemetry trace spans per handler
            cfg.AddOpenBehavior(typeof(CachingBehavior<,>)); // Smart caching
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(FeatureCheckBehavior<,>)); // Edition-based feature gating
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

        // Register Domain Event Publisher
        services.AddScoped<Events.IDomainEventPublisher, Events.MediatRDomainEventPublisher>();

        // Register Memory Cache (used by MemoryCacheService fallback)
        services.AddMemoryCache();

        return services;
    }
}
