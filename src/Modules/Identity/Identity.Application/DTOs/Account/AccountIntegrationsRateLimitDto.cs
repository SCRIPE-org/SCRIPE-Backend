namespace Identity.Application.DTOs.Account;

/// <summary>
/// Real-time API rate-limit policy and usage telemetry for <c>/account/integrations</c>.
/// Derived from server <c>RateLimiting</c> configuration and real database audit/PAT activity.
/// </summary>
/// <param name="RateLimitingEnabled">Whether active HTTP rate-limiting enforcement is enabled in server configuration.</param>
/// <param name="RequestsPerMinuteLimit">Active per-user requests-per-minute ceiling when rate limiting is enabled; otherwise <c>null</c>.</param>
/// <param name="ConfiguredRequestsPerMinuteLimit">Configured baseline per-user requests-per-minute policy ceiling, if configured.</param>
/// <param name="HourlyLimit">Active hourly request capacity (<c>RequestsPerMinuteLimit * 60</c>) when rate limiting is enabled; otherwise <c>null</c>.</param>
/// <param name="HourlyRequestsUsed">Real audited user and PAT activity events recorded in the trailing 1-hour UTC window.</param>
/// <param name="HourlyRemaining">Remaining hourly request budget when rate limiting is enabled; otherwise <c>null</c>.</param>
/// <param name="DailyRequestsUsed">Real audited user and PAT activity events recorded in the trailing 24-hour UTC window.</param>
/// <param name="RemainingQuotaPercentage">Remaining hourly quota percentage (<c>0.0..100.0</c>) when rate limiting is enabled; otherwise <c>null</c>.</param>
public sealed record AccountIntegrationsRateLimitDto(
    bool RateLimitingEnabled,
    int? RequestsPerMinuteLimit,
    int? ConfiguredRequestsPerMinuteLimit,
    int? HourlyLimit,
    int HourlyRequestsUsed,
    int? HourlyRemaining,
    int DailyRequestsUsed,
    double? RemainingQuotaPercentage
);
