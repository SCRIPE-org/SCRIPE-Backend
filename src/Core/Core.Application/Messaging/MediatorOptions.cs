namespace Core.Application.Cqrs;

/// <summary>
/// Configuration options for the NEXORA mediator.
/// Values are loaded from the <c>Mediator</c> section in appsettings, user secrets, or environment variables.
/// </summary>
public sealed class NexoraMediatorOptions
{
    /// <summary>
    /// Configuration section name used for mediator options.
    /// </summary>
    public const string SectionName = "Mediator";

    /// <summary>
    /// Default behavior order. Registration order is pre-handler order; post-handler behavior unwinds in reverse.
    /// </summary>
    public static readonly string[] DefaultPipelineOrder =
    [
        PipelineBehaviorNames.Logging,
        PipelineBehaviorNames.Validation,
        PipelineBehaviorNames.FeatureCheck,
        PipelineBehaviorNames.WebhookDispatch,
        PipelineBehaviorNames.Caching
    ];

    /// <summary>
    /// When true, every concrete scanned request contract must have exactly one registered handler.
    /// Override with <c>Mediator__ValidateRequestHandlerCoverage</c>.
    /// </summary>
    public bool ValidateRequestHandlerCoverage { get; set; } = true;

    /// <summary>
    /// Ordered list of built-in pipeline behaviors to register.
    /// Override with <c>Mediator__PipelineOrder__0</c>, <c>Mediator__PipelineOrder__1</c>, and so on.
    /// </summary>
    public string[]? PipelineOrder { get; set; }

    /// <summary>
    /// When true, startup validation rejects pipeline orders where validation or feature checks run after caching.
    /// Override with <c>Mediator__EnforceSecurityPipelineOrder</c>.
    /// </summary>
    public bool EnforceSecurityPipelineOrder { get; set; } = true;
}

/// <summary>
/// Stable names for built-in NEXORA mediator pipeline behaviors.
/// These names are intentionally short so they are easy to configure in appsettings and environment variables.
/// </summary>
public static class PipelineBehaviorNames
{
    /// <summary>
    /// Logs request start, completion, elapsed time, and unhandled errors.
    /// </summary>
    public const string Logging = "Logging";

    /// <summary>
    /// Runs FluentValidation validators and short-circuits invalid Result responses.
    /// </summary>
    public const string Validation = "Validation";

    /// <summary>
    /// Enforces edition and subscription feature gates for requests that opt in.
    /// </summary>
    public const string FeatureCheck = "FeatureCheck";

    /// <summary>
    /// Dispatches webhook events after successful commands.
    /// </summary>
    public const string WebhookDispatch = "WebhookDispatch";

    /// <summary>
    /// Performs query response caching and command cache invalidation.
    /// </summary>
    public const string Caching = "Caching";
}
