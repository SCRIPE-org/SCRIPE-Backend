using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Mapping;
using Core.Application.Messaging;
using Core.Application.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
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
        IConfiguration? configuration = null,
        params Type[] handlerAssemblyMarkerTypes
    )
    {
        if (configuration is not null)
        {
            services.Configure<MediatorOptions>(
                configuration.GetSection(MediatorOptions.SectionName));
        }
        else
        {
            services.AddOptions<MediatorOptions>();
        }

        var mediatorOptions = configuration?
            .GetSection(MediatorOptions.SectionName)
            .Get<MediatorOptions>() ?? new MediatorOptions();

        // Register NEXORA mediator with specified assemblies and configurable startup coverage validation.
        services.AddNexoraMediator(
            validateRequestCoverage: mediatorOptions.ValidateRequestHandlerCoverage,
            assemblyMarkerTypes: handlerAssemblyMarkerTypes);

        RegisterConfiguredPipelineBehaviors(services, mediatorOptions);
        // AuditBehavior removed - AuditableEntityInterceptor is the single source of truth

        // Register validators from all specified assemblies
        services.AddValidatorsFromAssemblyContaining(typeof(ApplicationServiceExtensions));
        foreach (var markerType in handlerAssemblyMarkerTypes)
        {
            services.AddValidatorsFromAssemblyContaining(markerType);
        }

        // Register DateTimeProvider
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        // Register NEXORA object mapping facade
        services.AddScoped<EncryptedIdMapper>();
        services.AddScoped<IMapper, NexoraObjectMapper>();

        // Register Webhook Event Registry (singleton — populated by IWebhookEventCatalog implementations)
        services.AddSingleton<IWebhookEventRegistry, WebhookEventRegistry>();

        // Register Core webhook event catalog (auto-discovered post-build alongside module catalogs)
        services.AddSingleton<IWebhookEventCatalog, CoreWebhookEventCatalog>();

        // Register Domain Event Publisher
        services.AddScoped<Events.IDomainEventPublisher, Events.NexoraDomainEventPublisher>();

        // Register Memory Cache (used by MemoryCacheService fallback)
        services.AddMemoryCache();

        return services;
    }

    /// <summary>
    /// Registers built-in mediator pipeline behaviors using the configured order.
    /// </summary>
    /// <param name="services">The service collection to update.</param>
    /// <param name="options">Mediator options loaded from configuration.</param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the configured pipeline contains unknown, duplicate, or unsafe behavior ordering.
    /// </exception>
    private static void RegisterConfiguredPipelineBehaviors(
        IServiceCollection services,
        MediatorOptions options)
    {
        var behaviorCatalog = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [PipelineBehaviorNames.Logging] = typeof(LoggingBehavior<,>),
            [PipelineBehaviorNames.Validation] = typeof(ValidationBehavior<,>),
            [PipelineBehaviorNames.FeatureCheck] = typeof(FeatureCheckBehavior<,>),
            [PipelineBehaviorNames.WebhookDispatch] = typeof(WebhookDispatchBehavior<,>),
            [PipelineBehaviorNames.Caching] = typeof(CachingBehavior<,>)
        };

        var configuredOrder = options.PipelineOrder is { Length: > 0 }
            ? options.PipelineOrder
            : MediatorOptions.DefaultPipelineOrder;

        var behaviorTypes = configuredOrder
            .Select(name => ResolveBehaviorType(name, behaviorCatalog))
            .ToArray();

        var duplicateBehavior = behaviorTypes
            .GroupBy(type => type)
            .FirstOrDefault(group => group.Skip(1).Any());

        if (duplicateBehavior is not null)
        {
            throw new InvalidOperationException(
                $"Mediator pipeline behavior '{duplicateBehavior.Key.Name}' is registered more than once.");
        }

        if (options.EnforceSecurityPipelineOrder)
        {
            ValidateSecurityPipelineOrder(behaviorTypes);
        }

        foreach (var behaviorType in behaviorTypes)
        {
            services.AddScoped(typeof(IPipelineBehavior<,>), behaviorType);
        }
    }

    /// <summary>
    /// Resolves a configured behavior name to its open generic implementation type.
    /// </summary>
    /// <param name="name">Behavior name from configuration.</param>
    /// <param name="behaviorCatalog">Known built-in behavior names and types.</param>
    /// <returns>The open generic pipeline behavior implementation type.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the configured name is unknown.</exception>
    private static Type ResolveBehaviorType(
        string name,
        IReadOnlyDictionary<string, Type> behaviorCatalog)
    {
        if (behaviorCatalog.TryGetValue(name.Trim(), out var behaviorType))
            return behaviorType;

        var allowedNames = string.Join(", ", behaviorCatalog.Keys.OrderBy(k => k));
        throw new InvalidOperationException(
            $"Unknown mediator pipeline behavior '{name}'. Allowed values: {allowedNames}.");
    }

    /// <summary>
    /// Enforces secure default ordering for validation, feature gating, caching, and webhook dispatch.
    /// </summary>
    /// <param name="behaviorTypes">Open generic pipeline behavior types in configured registration order.</param>
    /// <exception cref="InvalidOperationException">Thrown when caching would run before security gates.</exception>
    private static void ValidateSecurityPipelineOrder(IReadOnlyList<Type> behaviorTypes)
    {
        var cachingIndex = IndexOfBehavior(behaviorTypes, typeof(CachingBehavior<,>));
        if (cachingIndex < 0)
            return;

        var validationIndex = IndexOfBehavior(behaviorTypes, typeof(ValidationBehavior<,>));
        if (validationIndex > cachingIndex)
        {
            throw new InvalidOperationException(
                "Mediator pipeline order is unsafe: Validation must run before Caching.");
        }

        var featureCheckIndex = IndexOfBehavior(behaviorTypes, typeof(FeatureCheckBehavior<,>));
        if (featureCheckIndex > cachingIndex)
        {
            throw new InvalidOperationException(
                "Mediator pipeline order is unsafe: FeatureCheck must run before Caching.");
        }
    }

    /// <summary>
    /// Finds the configured index of one open generic pipeline behavior type.
    /// </summary>
    /// <param name="behaviorTypes">Open generic behavior types in registration order.</param>
    /// <param name="behaviorType">Open generic behavior type to locate.</param>
    /// <returns>The zero-based index when found; otherwise -1.</returns>
    private static int IndexOfBehavior(IReadOnlyList<Type> behaviorTypes, Type behaviorType)
    {
        for (var index = 0; index < behaviorTypes.Count; index++)
        {
            if (behaviorTypes[index] == behaviorType)
                return index;
        }

        return -1;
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
