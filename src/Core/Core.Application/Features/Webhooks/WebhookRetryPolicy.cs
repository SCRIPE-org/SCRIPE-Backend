using System.Globalization;
using Core.Domain.Entities;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Centralized retry classification, bounded backoff, Retry-After parsing, lease duration,
/// and URL host-redaction helpers shared by outbound webhook retry workers.
/// </summary>
public static class WebhookRetryPolicy
{
    /// <summary>
    /// Exponential backoff schedule applied after failed retryable attempts
    /// (attempt 1 -&gt; 10s, 2 -&gt; 60s, 3 -&gt; 5m, 4+ -&gt; 30m).
    /// </summary>
    public static readonly TimeSpan[] BaseBackoffDelays =
    [
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(30),
    ];

    /// <summary>
    /// Minimum delay honored for an explicit <c>Retry-After</c> header.
    /// </summary>
    public static readonly TimeSpan MinRetryAfterDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Hard upper bound for any retry delay or <c>Retry-After</c> header to prevent
    /// hostile endpoints from pinning retry slots indefinitely.
    /// </summary>
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(1);

    /// <summary>
    /// Atomic claim lease window pushed into <c>NextRetryAt</c> while a worker executes
    /// a delivery attempt. Exceeds the 30s HTTP timeout with margin for DB commit while
    /// remaining reclaimable if the worker crashes mid-flight.
    /// </summary>
    public static readonly TimeSpan ClaimLeaseDuration = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Upper bound on additive jitter fraction applied to non-<c>Retry-After</c> backoff.
    /// </summary>
    public const double MaxJitterFraction = 0.20;

    /// <summary>
    /// Error message prefix emitted when outbound SSRF policy rejects a target URL.
    /// </summary>
    public const string SsrfBlockedErrorPrefix = "URL blocked";

    /// <summary>
    /// Returns <see langword="true"/> when a non-2xx HTTP status code is transient and safe to retry
    /// (<c>0</c> network/timeout, <c>408</c>, <c>429</c>, or <c>5xx</c>).
    /// Non-retryable client errors (<c>400</c>, <c>401</c>, <c>403</c>, <c>404</c>, <c>410</c>, <c>422</c>, etc.)
    /// return <see langword="false"/> and must be dead-lettered immediately.
    /// </summary>
    public static bool IsRetryableHttpStatus(int httpStatusCode) =>
        httpStatusCode == 0
        || httpStatusCode == 408
        || httpStatusCode == 429
        || (httpStatusCode >= 500 && httpStatusCode <= 599);

    /// <summary>
    /// Returns <see langword="true"/> when a failed delivery attempt must be dead-lettered immediately
    /// without consuming remaining retry attempts.
    /// </summary>
    public static bool ShouldDeadLetterImmediately(int httpStatusCode, string? errorMessage)
    {
        if (
            httpStatusCode == 0
            && !string.IsNullOrEmpty(errorMessage)
            && errorMessage.StartsWith(SsrfBlockedErrorPrefix, StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        if (httpStatusCode >= 200 && httpStatusCode <= 299)
            return false;

        return !IsRetryableHttpStatus(httpStatusCode);
    }

    /// <summary>
    /// Parses an HTTP <c>Retry-After</c> header value supporting both delta-seconds and HTTP-date formats,
    /// returning a bounded <see cref="TimeSpan"/> in <c>[MinRetryAfterDelay, MaxRetryDelay]</c>, or
    /// <see langword="null"/> when empty or malformed.
    /// </summary>
    public static TimeSpan? ParseRetryAfter(string? headerValue, DateTimeOffset utcNow)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
            return null;

        var trimmed = headerValue.Trim();
        if (
            long.TryParse(
                trimmed,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var deltaSeconds
            )
        )
        {
            if (deltaSeconds <= 0)
                return MinRetryAfterDelay;

            var maxSeconds = (long)MaxRetryDelay.TotalSeconds;
            return TimeSpan.FromSeconds(Math.Min(deltaSeconds, maxSeconds));
        }

        if (
            DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var retryAtUtc
            )
        )
        {
            var delay = retryAtUtc - utcNow;
            return ClampRetryAfter(delay);
        }

        return null;
    }

    /// <summary>
    /// Clamps a parsed <c>Retry-After</c> duration to <c>[MinRetryAfterDelay, MaxRetryDelay]</c>.
    /// </summary>
    public static TimeSpan ClampRetryAfter(TimeSpan rawDelay)
    {
        if (rawDelay < MinRetryAfterDelay)
            return MinRetryAfterDelay;

        if (rawDelay > MaxRetryDelay)
            return MaxRetryDelay;

        return rawDelay;
    }

    /// <summary>
    /// Computes the next retry delay for a retryable failure.
    /// For HTTP <c>429</c> responses carrying a <paramref name="retryAfterHeader"/>, honors the bounded
    /// server hint directly. Otherwise applies exponential backoff with bounded additive jitter.
    /// </summary>
    public static TimeSpan ComputeNextRetryDelay(
        int attemptNumber,
        int httpStatusCode,
        TimeSpan? retryAfterHeader = null,
        double jitterFactor = 0.0
    )
    {
        if (httpStatusCode == 429 && retryAfterHeader.HasValue)
            return ClampRetryAfter(retryAfterHeader.Value);

        var index = Math.Clamp(attemptNumber - 1, 0, BaseBackoffDelays.Length - 1);
        var baseDelay = BaseBackoffDelays[index];
        var clampedJitter = Math.Clamp(jitterFactor, 0.0, 1.0);
        var jitteredSeconds = baseDelay.TotalSeconds * (1.0 + (clampedJitter * MaxJitterFraction));
        var delay = TimeSpan.FromSeconds(jitteredSeconds);
        return delay > MaxRetryDelay ? MaxRetryDelay : delay;
    }

    /// <summary>
    /// Computes the next retry delay honoring a subscription's persisted
    /// <see cref="WebhookSubscription.RetryBackoffStrategy"/>,
    /// <see cref="WebhookSubscription.InitialRetryDelaySeconds"/>, and
    /// <see cref="WebhookSubscription.MaxRetryDelaySeconds"/> settings.
    /// HTTP <c>429</c> responses with a <paramref name="retryAfterHeader"/> continue to honor
    /// the server hint clamped to <c>[MinRetryAfterDelay, MaxRetryDelay]</c>.
    /// </summary>
    public static TimeSpan ComputeNextRetryDelay(
        WebhookSubscription subscription,
        int attemptNumber,
        int httpStatusCode,
        TimeSpan? retryAfterHeader = null,
        double jitterFactor = 0.0
    )
    {
        if (httpStatusCode == 429 && retryAfterHeader.HasValue)
            return ClampRetryAfter(retryAfterHeader.Value);

        var maxDelaySeconds = Math.Clamp(subscription.MaxRetryDelaySeconds, 10, 86_400);
        var initialDelaySeconds = Math.Clamp(
            subscription.InitialRetryDelaySeconds,
            1,
            Math.Min(300, maxDelaySeconds)
        );
        var attempt = Math.Max(1, attemptNumber);

        double baseSeconds = subscription.RetryBackoffStrategy switch
        {
            WebhookRetryBackoffStrategy.Fixed => initialDelaySeconds,
            WebhookRetryBackoffStrategy.Linear => Math.Min(
                (double)initialDelaySeconds * attempt,
                maxDelaySeconds
            ),
            _ => Math.Min(
                initialDelaySeconds * Math.Pow(2.0, Math.Clamp(attempt - 1, 0, 20)),
                maxDelaySeconds
            ),
        };

        var clampedJitter = Math.Clamp(jitterFactor, 0.0, 1.0);
        var jitteredSeconds = baseSeconds * (1.0 + (clampedJitter * MaxJitterFraction));
        var boundedSeconds = Math.Clamp(jitteredSeconds, initialDelaySeconds, maxDelaySeconds);
        return TimeSpan.FromSeconds(boundedSeconds);
    }

    /// <summary>
    /// Returns a log-safe <c>scheme://host</c> representation stripping path, query string,
    /// fragment, and userinfo so secret tokens in URLs never enter structured logs.
    /// </summary>
    public static string GetSafeLogHost(string? url)
    {
        if (
            string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || string.IsNullOrEmpty(uri.Host)
        )
        {
            return "[invalid-url]";
        }

        return $"{uri.Scheme}://{uri.Host}";
    }
}
