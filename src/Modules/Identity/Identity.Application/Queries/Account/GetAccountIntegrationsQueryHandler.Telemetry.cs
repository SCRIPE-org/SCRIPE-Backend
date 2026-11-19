using Core.Domain.Entities;
using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Telemetry projection helpers for <see cref="GetAccountIntegrationsQueryHandler"/>.
/// </summary>
public sealed partial class GetAccountIntegrationsQueryHandler
{
    private async Task<(
        AccountIntegrationsRateLimitDto Telemetry,
        Dictionary<Guid, int> PatDailyCounts
    )> BuildTelemetryAsync(
        Guid adminId,
        IReadOnlyList<PersonalAccessToken> pats,
        CancellationToken ct
    )
    {
        var (rateLimitingEnabled, configuredPerUserRpm) = ResolveRateLimitPolicy();
        int? activeRpm = rateLimitingEnabled ? configuredPerUserRpm : null;
        int? hourlyLimit = activeRpm.HasValue ? activeRpm.Value * 60 : null;

        var utcNow = DateTime.UtcNow;
        var oneHourAgo = utcNow.AddHours(-1);
        var twentyFourHoursAgo = utcNow.AddHours(-24);

        var (hourlyRequestsUsed, dailyRequestsUsed, patDailyCounts) = await QueryAuditUsageAsync(
            adminId,
            pats,
            utcNow,
            oneHourAgo,
            twentyFourHoursAgo,
            ct
        );

        var patsUsedLastHour = pats.Count(p =>
            p.LastUsedAtUtc.HasValue && p.LastUsedAtUtc.Value >= oneHourAgo
        );
        var patsUsedLastDay = pats.Count(p =>
            p.LastUsedAtUtc.HasValue && p.LastUsedAtUtc.Value >= twentyFourHoursAgo
        );

        hourlyRequestsUsed = Math.Max(hourlyRequestsUsed, patsUsedLastHour);
        dailyRequestsUsed = Math.Max(dailyRequestsUsed, patsUsedLastDay);

        int? hourlyRemaining = hourlyLimit.HasValue
            ? Math.Max(0, hourlyLimit.Value - hourlyRequestsUsed)
            : null;

        double? remainingQuotaPercentage =
            hourlyLimit is > 0 && hourlyRemaining.HasValue
                ? Math.Round(
                    hourlyRemaining.Value * 100.0 / hourlyLimit.Value,
                    1,
                    MidpointRounding.AwayFromZero
                )
                : null;

        var telemetry = new AccountIntegrationsRateLimitDto(
            rateLimitingEnabled,
            activeRpm,
            configuredPerUserRpm,
            hourlyLimit,
            hourlyRequestsUsed,
            hourlyRemaining,
            dailyRequestsUsed,
            remainingQuotaPercentage
        );

        return (telemetry, patDailyCounts);
    }

    private (bool RateLimitingEnabled, int? ConfiguredPerUserRpm) ResolveRateLimitPolicy()
    {
        var rateLimitingSection = _configuration?.GetSection("RateLimiting");
        var hasRateLimitingSection =
            rateLimitingSection is not null && rateLimitingSection.Exists();

        var rateLimitingEnabled =
            hasRateLimitingSection
            && (
                !bool.TryParse(rateLimitingSection!["Enabled"], out var enabledFlag) || enabledFlag
            );

        int? configuredPerUserRpm = null;
        if (hasRateLimitingSection)
        {
            configuredPerUserRpm =
                int.TryParse(rateLimitingSection!["PerUserLimit"], out var parsedPerUser)
                && parsedPerUser > 0
                    ? parsedPerUser
                    : DefaultPerUserRateLimitPerMinute;
        }

        return (rateLimitingEnabled, configuredPerUserRpm);
    }

    private async Task<(
        int HourlyUsed,
        int DailyUsed,
        Dictionary<Guid, int> PatDailyCounts
    )> QueryAuditUsageAsync(
        Guid adminId,
        IReadOnlyList<PersonalAccessToken> pats,
        DateTime utcNow,
        DateTime oneHourAgo,
        DateTime twentyFourHoursAgo,
        CancellationToken ct
    )
    {
        var hourlyRequestsUsed = 0;
        var dailyRequestsUsed = 0;
        var patDailyCounts = new Dictionary<Guid, int>();

        if (_auditLogRepository is null)
            return (hourlyRequestsUsed, dailyRequestsUsed, patDailyCounts);

        var dailyPaged = await _auditLogRepository.GetSecurityEventsForUserPagedAsync(
            adminId,
            page: 1,
            pageSize: 100,
            search: null,
            category: "All",
            fromUtc: twentyFourHoursAgo,
            toUtc: utcNow,
            ct: ct
        );

        if (dailyPaged is null)
            return (hourlyRequestsUsed, dailyRequestsUsed, patDailyCounts);

        dailyRequestsUsed = dailyPaged.TotalCount;

        if (dailyPaged.TotalCount <= dailyPaged.Items.Count)
        {
            hourlyRequestsUsed = dailyPaged.Items.Count(a => a.Timestamp >= oneHourAgo);
        }
        else
        {
            var hourlyPaged = await _auditLogRepository.GetSecurityEventsForUserPagedAsync(
                adminId,
                page: 1,
                pageSize: 1,
                search: null,
                category: "All",
                fromUtc: oneHourAgo,
                toUtc: utcNow,
                ct: ct
            );
            hourlyRequestsUsed = hourlyPaged?.TotalCount ?? 0;
        }

        if (pats.Count > 0 && dailyPaged.Items.Count > 0)
        {
            AccumulatePatAuditMatches(pats, dailyPaged.Items, patDailyCounts);
        }

        return (hourlyRequestsUsed, dailyRequestsUsed, patDailyCounts);
    }

    private static void AccumulatePatAuditMatches(
        IReadOnlyList<PersonalAccessToken> pats,
        IReadOnlyList<AuditLog> logs,
        Dictionary<Guid, int> patDailyCounts
    )
    {
        foreach (var log in logs)
        {
            foreach (var pat in pats)
            {
                var patIdText = pat.Id.ToString();
                if (
                    string.Equals(log.EntityId, patIdText, StringComparison.OrdinalIgnoreCase)
                    || (
                        !string.IsNullOrEmpty(log.Metadata)
                        && log.Metadata.Contains(patIdText, StringComparison.OrdinalIgnoreCase)
                    )
                    || (
                        !string.IsNullOrEmpty(log.NewValues)
                        && log.NewValues.Contains(patIdText, StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    patDailyCounts[pat.Id] = patDailyCounts.GetValueOrDefault(pat.Id) + 1;
                }
            }
        }
    }
}
