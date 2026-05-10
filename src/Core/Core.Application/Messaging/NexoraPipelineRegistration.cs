using AstraFlow.Mediator;
using Core.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Cqrs;

/// <summary>
/// Registers and validates NEXORA mediator pipeline behaviors from configuration.
/// Keeping this policy outside the root application DI class makes the composition root
/// easier to scan while preserving one authoritative place for pipeline safety rules.
/// </summary>
public static class NexoraPipelineRegistration
{
    private static readonly IReadOnlyDictionary<string, Type> BehaviorCatalog =
        new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [PipelineBehaviorNames.Logging] = typeof(LoggingBehavior<,>),
            [PipelineBehaviorNames.Validation] = typeof(ValidationBehavior<,>),
            [PipelineBehaviorNames.FeatureCheck] = typeof(FeatureCheckBehavior<,>),
            [PipelineBehaviorNames.WebhookDispatch] = typeof(WebhookDispatchBehavior<,>),
            [PipelineBehaviorNames.Caching] = typeof(CachingBehavior<,>)
        };

    /// <summary>
    /// Registers built-in mediator pipeline behaviors using the configured order.
    /// </summary>
    /// <param name="services">The service collection to update.</param>
    /// <param name="options">Mediator options loaded from configuration.</param>
    /// <returns>The same service collection for fluent registration.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the configured pipeline contains unknown, duplicate, or unsafe behavior ordering.
    /// </exception>
    public static IServiceCollection AddConfiguredNexoraPipelineBehaviors(
        this IServiceCollection services,
        NexoraMediatorOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        var configuredOrder = options.PipelineOrder is { Length: > 0 }
            ? options.PipelineOrder
            : NexoraMediatorOptions.DefaultPipelineOrder;

        var behaviorTypes = configuredOrder
            .Select(ResolveBehaviorType)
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

        return services;
    }

    /// <summary>
    /// Resolves a configured behavior name to its open generic implementation type.
    /// </summary>
    /// <param name="name">Behavior name from configuration.</param>
    /// <returns>The open generic pipeline behavior implementation type.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the configured name is unknown.</exception>
    private static Type ResolveBehaviorType(string name)
    {
        if (BehaviorCatalog.TryGetValue(name.Trim(), out var behaviorType))
            return behaviorType;

        var allowedNames = string.Join(", ", BehaviorCatalog.Keys.OrderBy(k => k));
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
