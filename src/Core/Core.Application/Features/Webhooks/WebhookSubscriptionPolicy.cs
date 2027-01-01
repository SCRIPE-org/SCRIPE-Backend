using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Central policy helpers for webhook delivery bounds, retry-policy audit snapshots,
/// and fail-closed catalog materialization when <c>SubscribeAllEvents</c> is enabled.
/// </summary>
public static class WebhookSubscriptionPolicy
{
    /// <summary>Wire prefix applied to newly issued and rotated webhook HMAC signing secrets.</summary>
    public const string SigningSecretPrefix = "sc_whsec_";

    public const int MinTimeoutSeconds = 1;
    public const int MaxTimeoutSeconds = 60;
    public const int MinInitialRetryDelaySeconds = 1;
    public const int MaxInitialRetryDelaySeconds = 300;
    public const int MinMaxRetryDelaySeconds = 10;
    public const int MaxMaxRetryDelaySeconds = 86_400;
    public const int MinAlertFailureRatePercent = 1;
    public const int MaxAlertFailureRatePercent = 100;
    public const int MinAlertWindowMinutes = 5;
    public const int MaxAlertWindowMinutes = 1_440;

    private static readonly string[] PlatformOnlyPrefixes =
    [
        "tenant.",
        "edition.",
        "edition_version.",
        "feature.",
        "promotion.",
        "tenant_feature.",
        "marketplace.submission_",
    ];

    private static readonly IReadOnlySet<string> PlatformOnlyKeys = new HashSet<string>(
        [
            "marketplace.developer_verified",
            "marketplace.payout_processed",
            "commission.recorded",
            "audit.action",
        ],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Returns <see langword="true"/> for event keys restricted to platform/system subscriptions.
    /// </summary>
    public static bool IsPlatformOnlyEvent(string? eventKey)
    {
        if (string.IsNullOrWhiteSpace(eventKey))
            return true;

        var key = eventKey.Trim();
        if (string.Equals(key, "*", StringComparison.Ordinal))
            return true;

        if (PlatformOnlyKeys.Contains(key))
            return true;

        return PlatformOnlyPrefixes.Any(prefix =>
            key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        );
    }

    /// <summary>
    /// Checks whether a subscription scope is permitted to receive the specified event key.
    /// </summary>
    public static bool IsEventAllowedForScope(
        string? eventKey,
        Guid? ownerTenantId,
        WebhookScope scope
    )
    {
        var isPlatformScope =
            ownerTenantId is null
            && (scope == WebhookScope.PlatformOnly || scope == WebhookScope.AllTenants);

        if (isPlatformScope)
            return !string.IsNullOrWhiteSpace(eventKey);

        return !IsPlatformOnlyEvent(eventKey);
    }

    /// <summary>
    /// Fail-closed materializer for <c>SubscribeAllEvents = true</c>.
    /// Resolves only concrete, scope-authorized event keys from <paramref name="eventRegistry"/>
    /// (never wildcard <c>"*"</c>, never platform-only keys for tenant subscriptions).
    /// </summary>
    public static Result<string[]> ResolveSubscribeAllEvents(
        Guid? ownerTenantId,
        WebhookScope scope,
        IWebhookEventRegistry? eventRegistry
    )
    {
        if (eventRegistry is null)
        {
            return Result.Failure<string[]>(
                Error.Validation(
                    "Webhook.EventCatalogUnavailable",
                    "Webhook event catalog is unavailable; cannot resolve SubscribeAllEvents."
                )
            );
        }

        var catalog = eventRegistry.GetAll();
        if (catalog.Count == 0)
        {
            return Result.Failure<string[]>(
                Error.Validation(
                    "Webhook.EventCatalogUnavailable",
                    "Webhook event catalog is empty; cannot resolve SubscribeAllEvents."
                )
            );
        }

        var resolved = catalog
            .Select(item => item.Key?.Trim() ?? string.Empty)
            .Where(key =>
                !string.IsNullOrEmpty(key)
                && !string.Equals(key, "*", StringComparison.Ordinal)
                && IsEventAllowedForScope(key, ownerTenantId, scope)
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (resolved.Length == 0)
        {
            return Result.Failure<string[]>(
                Error.Validation(
                    "Webhook.NoAuthorizedEvents",
                    "No authorized webhook events are available for this subscription scope."
                )
            );
        }

        return Result.Success(resolved);
    }

    /// <summary>
    /// Validates combined delivery policy, retry backoff, and alerting settings.
    /// </summary>
    public static Result ValidateDeliveryAndAlertingPolicy(
        int timeoutSeconds,
        int initialRetryDelaySeconds,
        int maxRetryDelaySeconds,
        int alertFailureRatePercent,
        int alertWindowMinutes
    )
    {
        if (timeoutSeconds is < MinTimeoutSeconds or > MaxTimeoutSeconds)
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidTimeout",
                    $"TimeoutSeconds must be between {MinTimeoutSeconds} and {MaxTimeoutSeconds}."
                )
            );
        }

        if (
            initialRetryDelaySeconds
            is < MinInitialRetryDelaySeconds or > MaxInitialRetryDelaySeconds
        )
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidRetryPolicy",
                    $"InitialRetryDelaySeconds must be between {MinInitialRetryDelaySeconds} and {MaxInitialRetryDelaySeconds}."
                )
            );
        }

        if (maxRetryDelaySeconds is < MinMaxRetryDelaySeconds or > MaxMaxRetryDelaySeconds)
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidRetryPolicy",
                    $"MaxRetryDelaySeconds must be between {MinMaxRetryDelaySeconds} and {MaxMaxRetryDelaySeconds}."
                )
            );
        }

        if (maxRetryDelaySeconds < initialRetryDelaySeconds)
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidRetryPolicy",
                    "MaxRetryDelaySeconds must be greater than or equal to InitialRetryDelaySeconds."
                )
            );
        }

        if (
            alertFailureRatePercent
            is < MinAlertFailureRatePercent or > MaxAlertFailureRatePercent
        )
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidAlerting",
                    $"AlertFailureRatePercent must be between {MinAlertFailureRatePercent} and {MaxAlertFailureRatePercent}."
                )
            );
        }

        if (alertWindowMinutes is < MinAlertWindowMinutes or > MaxAlertWindowMinutes)
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidAlerting",
                    $"AlertWindowMinutes must be between {MinAlertWindowMinutes} and {MaxAlertWindowMinutes}."
                )
            );
        }

        return Result.Success();
    }

    /// <summary>
    /// Formats a deterministic, non-sensitive audit snapshot for retry/timeout/DLQ policy changes.
    /// </summary>
    public static string FormatRetryPolicySnapshot(WebhookSubscription sub) =>
        $"timeout={sub.TimeoutSeconds};strategy={sub.RetryBackoffStrategy};"
        + $"initialDelay={sub.InitialRetryDelaySeconds};maxDelay={sub.MaxRetryDelaySeconds};"
        + $"maxRetries={sub.MaxRetries};maxConsecutiveFailures={sub.MaxConsecutiveFailures};"
        + $"deadLetter={sub.DeadLetterEnabled}";
}
