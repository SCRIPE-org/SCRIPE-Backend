using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Returns zero-secret KPI counts, gap-filled daily delivery trend, top 5 endpoint rankings
/// (scheme+host only), and per-endpoint usage meters for the webhooks command center.
/// </summary>
public sealed record GetWebhookDashboardSummaryQuery(
    int Days = 30,
    string? Environment = null
) : IQuery<Result<WebhookDashboardSummaryResponse>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";

    /// <summary>Dual module and sub-feature gates enforced alongside handler verification.</summary>
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.Webhooks.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetWebhookDashboardSummaryQuery"/>.
/// Strictly projects non-sensitive metrics (zero signing secrets, headers, payloads, response bodies, or raw URL queries).
/// </summary>
public sealed class GetWebhookDashboardSummaryQueryHandler
    : IRequestHandler<GetWebhookDashboardSummaryQuery, Result<WebhookDashboardSummaryResponse>>
{
    private const int MinDays = 1;
    private const int MaxDays = 90;
    private const int MaxTopEndpoints = 5;

    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;

    public GetWebhookDashboardSummaryQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<WebhookDashboardSummaryResponse>> Handle(
        GetWebhookDashboardSummaryQuery request,
        CancellationToken cancellationToken
    )
    {
        Guid? resolvedTenantId =
            CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);
        if (!_currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue)
        {
            return Result.Failure<WebhookDashboardSummaryResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected user or belong to a tenant to view webhook analytics."
                )
            );
        }

        // Enforce both module and sub-feature gates explicitly even on pre-RequiredFeatureNames hosts.
        if (resolvedTenantId.HasValue && _featureChecker is not null)
        {
            var moduleEnabled = await _featureChecker.IsEnabledAsync(
                resolvedTenantId.Value,
                "Integrations.Enabled",
                cancellationToken
            );
            var webhooksEnabled = await _featureChecker.IsEnabledAsync(
                resolvedTenantId.Value,
                "Integrations.Webhooks.Enabled",
                cancellationToken
            );
            if (!moduleEnabled || !webhooksEnabled)
            {
                return Result.Failure<WebhookDashboardSummaryResponse>(
                    Error.Forbidden(
                        "Feature.Disabled",
                        "Webhooks feature is not enabled for this tenant."
                    )
                );
            }
        }

        WebhookEnvironment? environmentFilter = null;
        if (request.Environment is not null)
        {
            if (!WebhookEnvironmentExtensions.TryParseStrict(request.Environment, out var env))
            {
                return Result.Failure<WebhookDashboardSummaryResponse>(
                    Error.Validation(
                        "Webhook.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }

            environmentFilter = env;
        }

        var days = Math.Clamp(request.Days, MinDays, MaxDays);
        Guid? scopeTenantId =
            _currentUser.IsSystemProtectedUser && !resolvedTenantId.HasValue
                ? null
                : resolvedTenantId;

        var subs = await _repo.GetAllByTenantAsync(scopeTenantId, cancellationToken);
        if (environmentFilter.HasValue)
        {
            subs = subs.Where(s => s.Environment == environmentFilter.Value).ToList();
        }

        var totalEndpoints = subs.Count;
        var activeEndpoints = subs.Count(s => s.IsActive);
        var autoDisabledList = subs
            .Where(s => !s.IsActive && IsAutoDisabled(s))
            .ToList();
        var autoDisabledEndpoints = autoDisabledList.Count;
        var inactiveEndpoints = totalEndpoints - activeEndpoints;
        var autoDisabledIds = autoDisabledList
            .Select(s => _idEncryption.Encrypt(s.Id))
            .ToList();

        var utcNow = DateTime.UtcNow;
        var periodEndDate = DateOnly.FromDateTime(utcNow);
        var periodStartDate = periodEndDate.AddDays(-(days - 1));
        var currentFromUtc = periodStartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var previousFromUtc = currentFromUtc.AddDays(-days);
        var previousToUtc = currentFromUtc.AddTicks(-1);

        var subIds = subs.Select(s => s.Id).ToList();
        var allLogs =
            subIds.Count > 0
                ? await _repo.GetDashboardLogMetricsAsync(
                    scopeTenantId,
                    previousFromUtc,
                    utcNow,
                    subIds,
                    cancellationToken
                )
                : [];

        var currentLogs = allLogs.Where(l => l.CreatedAt >= currentFromUtc).ToList();
        var previousDeliveries = allLogs.Count(l =>
            l.CreatedAt >= previousFromUtc && l.CreatedAt <= previousToUtc
        );
        var totalDeliveriesPeriod = currentLogs.Count;
        var deliveredPeriod = currentLogs.Count(l => l.IsSuccess);
        var failedPeriod = currentLogs.Count(l =>
            l.Status is DeliveryStatus.Retrying or DeliveryStatus.DeadLettered or DeliveryStatus.Failed
        );
        var deadLetteredTotal = currentLogs.Count(l => l.Status == DeliveryStatus.DeadLettered);
        var retryingTotal = currentLogs.Count(l => l.Status == DeliveryStatus.Retrying);
        var successRatePct =
            totalDeliveriesPeriod > 0
                ? Math.Round((double)deliveredPeriod / totalDeliveriesPeriod * 100.0, 1)
                : 0.0;
        var avgLatencyMs =
            totalDeliveriesPeriod > 0
                ? Math.Round(currentLogs.Average(l => l.LatencyMs), 1)
                : 0.0;
        double? deltaPct =
            previousDeliveries > 0
                ? Math.Round(
                    (double)(totalDeliveriesPeriod - previousDeliveries)
                        / previousDeliveries
                        * 100.0,
                    1
                )
                : null;

        // Build gap-filled daily delivery trend across the exact requested day window.
        var logsByDay = currentLogs
            .GroupBy(l => DateOnly.FromDateTime(l.CreatedAt))
            .ToDictionary(g => g.Key, g => g.ToList());

        var dailyTrend = new List<WebhookDailyTrendPoint>(days);
        for (var i = 0; i < days; i++)
        {
            var day = periodStartDate.AddDays(i);
            if (logsByDay.TryGetValue(day, out var dayRows) && dayRows.Count > 0)
            {
                var dayDelivered = dayRows.Count(r => r.IsSuccess);
                var dayFailed = dayRows.Count(r =>
                    r.Status is DeliveryStatus.Retrying or DeliveryStatus.DeadLettered or DeliveryStatus.Failed
                );
                dailyTrend.Add(
                    new WebhookDailyTrendPoint(
                        Date: day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        Total: dayRows.Count,
                        Delivered: dayDelivered,
                        Failed: dayFailed,
                        AvgLatencyMs: Math.Round(dayRows.Average(r => r.LatencyMs), 1)
                    )
                );
            }
            else
            {
                dailyTrend.Add(
                    new WebhookDailyTrendPoint(
                        Date: day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        Total: 0,
                        Delivered: 0,
                        Failed: 0,
                        AvgLatencyMs: 0
                    )
                );
            }
        }

        var logsBySub = currentLogs
            .GroupBy(l => l.SubscriptionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var perEndpointUsage = new List<WebhookEndpointUsageItem>(subs.Count);
        var topCandidates = new List<WebhookTopEndpointItem>(subs.Count);

        foreach (var sub in subs)
        {
            var encryptedId = _idEncryption.Encrypt(sub.Id);
            var isAutoDisabled = !sub.IsActive && IsAutoDisabled(sub);

            long subTotal = 0;
            long subDelivered = 0;
            long subFailed = 0;
            if (logsBySub.TryGetValue(sub.Id, out var subRows))
            {
                subTotal = subRows.Count;
                subDelivered = subRows.Count(r => r.IsSuccess);
                subFailed = subRows.Count(r =>
                    r.Status is DeliveryStatus.Retrying or DeliveryStatus.DeadLettered or DeliveryStatus.Failed
                );
            }

            var subSuccessRate =
                subTotal > 0 ? Math.Round((double)subDelivered / subTotal * 100.0, 1) : 0.0;
            var sharePct =
                totalDeliveriesPeriod > 0
                    ? Math.Round((double)subTotal / totalDeliveriesPeriod * 100.0, 1)
                    : 0.0;

            perEndpointUsage.Add(
                new WebhookEndpointUsageItem(
                    SubscriptionId: encryptedId,
                    DeliveriesInPeriod: subTotal,
                    SuccessRatePct: subSuccessRate,
                    FailedCount: subFailed,
                    ConsecutiveFailures: sub.ConsecutiveFailures,
                    IsAutoDisabled: isAutoDisabled
                )
            );

            topCandidates.Add(
                new WebhookTopEndpointItem(
                    Id: encryptedId,
                    Name: sub.Name,
                    UrlHost: BuildSafeOrigin(sub.Url),
                    Description: sub.Description,
                    Environment: sub.Environment.ToString(),
                    UseCase: sub.UseCase,
                    IconKey: sub.IconKey,
                    IconColor: sub.IconColor,
                    DeliveriesInPeriod: subTotal,
                    DeliveredCount: subDelivered,
                    FailedCount: subFailed,
                    SuccessRatePct: subSuccessRate,
                    SharePct: sharePct,
                    IsAutoDisabled: isAutoDisabled
                )
            );
        }

        var topEndpoints = topCandidates
            .OrderByDescending(e => e.DeliveriesInPeriod)
            .ThenBy(e => e.Name ?? e.UrlHost, StringComparer.OrdinalIgnoreCase)
            .Take(MaxTopEndpoints)
            .ToList();

        return Result.Success(
            new WebhookDashboardSummaryResponse(
                Days: days,
                TotalEndpoints: totalEndpoints,
                ActiveEndpoints: activeEndpoints,
                DisabledEndpoints: inactiveEndpoints,
                AutoDisabledEndpoints: autoDisabledEndpoints,
                TotalDeliveriesPeriod: totalDeliveriesPeriod,
                PreviousPeriodDeliveries: previousDeliveries,
                DeltaPct: deltaPct,
                DeliveredCount: deliveredPeriod,
                FailedCount: failedPeriod,
                DeadLetteredCount: deadLetteredTotal,
                RetryingCount: retryingTotal,
                SuccessRatePct: successRatePct,
                AvgLatencyMs: avgLatencyMs,
                DailyTrend: dailyTrend,
                TopEndpoints: topEndpoints,
                PerEndpointUsage: perEndpointUsage,
                AutoDisabledIds: autoDisabledIds
            )
        );
    }

    private static string BuildSafeOrigin(string? url)
    {
        if (
            string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || string.IsNullOrEmpty(uri.Host)
        )
        {
            return string.Empty;
        }

        var scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != "https" && scheme != "http")
            return string.Empty;

        var host = uri.Host.ToLowerInvariant();
        return uri.IsDefaultPort ? $"{scheme}://{host}" : $"{scheme}://{host}:{uri.Port}";
    }

    private static bool IsAutoDisabled(Core.Domain.Entities.WebhookSubscription sub) =>
        string.Equals(sub.LastDeliveryStatus, "Auto-disabled", StringComparison.OrdinalIgnoreCase)
        || (sub.MaxConsecutiveFailures > 0 && sub.ConsecutiveFailures >= sub.MaxConsecutiveFailures);
}
