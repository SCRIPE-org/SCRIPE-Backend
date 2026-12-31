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

    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetWebhookDashboardSummaryQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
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
        var totalEventSubscriptions = subs.Sum(static s => s.Events.Length);
        var autoDisabledList = subs
            .Where(s => !s.IsActive && WebhookDashboardMetricsHelper.IsAutoDisabled(s))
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
        var previousLogs = allLogs
            .Where(l => l.CreatedAt >= previousFromUtc && l.CreatedAt <= previousToUtc)
            .ToList();
        var previousDeliveries = previousLogs.Count;
        var previousDelivered = previousLogs.Count(l => l.IsSuccess);
        var previousFailed = previousLogs.Count(l =>
            l.Status is DeliveryStatus.Retrying or DeliveryStatus.DeadLettered or DeliveryStatus.Failed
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
        var p95LatencyMs = WebhookDashboardMetricsHelper.ComputeP95LatencyMs(currentLogs);
        double? successRateDeltaPp =
            previousDeliveries > 0
                ? Math.Round(
                    successRatePct - Math.Round((double)previousDelivered / previousDeliveries * 100.0, 1),
                    1
                )
                : null;
        double? failedDeltaPct =
            previousFailed > 0
                ? Math.Round((double)(failedPeriod - previousFailed) / previousFailed * 100.0, 1)
                : null;
        double? deltaPct =
            previousDeliveries > 0
                ? Math.Round(
                    (double)(totalDeliveriesPeriod - previousDeliveries)
                        / previousDeliveries
                        * 100.0,
                    1
                )
                : null;

        // Build gap-filled daily delivery trend and per-endpoint rankings with FLS parity.
        var restrictedFields = await WebhookDashboardMetricsHelper.GetRestrictedFieldsUnionAsync(
            _restrictedFieldsResolver,
            _currentUser,
            cancellationToken
        );
        var hideTotal = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "totalDeliveries"
        );
        var hideDelivered = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "successfulDeliveries"
        );
        var hideFailed = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "failedDeliveries"
        );
        var hideRate = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "successRate"
        );
        var hideP95 = WebhookDashboardMetricsHelper.IsRestricted(
            restrictedFields,
            "p95LatencyMs"
        );
        var hideAnyVolume = hideTotal || hideDelivered || hideFailed;

        var dailyTrend = hideAnyVolume
            ? []
            : WebhookDashboardMetricsHelper.BuildDailyTrend(periodStartDate, days, currentLogs);
        var (topEndpoints, perEndpointUsage) =
            WebhookDashboardMetricsHelper.BuildEndpointBreakdowns(
                subs,
                currentLogs,
                totalDeliveriesPeriod,
                _idEncryption,
                restrictedFields
            );

        return Result.Success(
            new WebhookDashboardSummaryResponse(
                Days: days,
                TotalEndpoints: totalEndpoints,
                ActiveEndpoints: activeEndpoints,
                DisabledEndpoints: inactiveEndpoints,
                AutoDisabledEndpoints: autoDisabledEndpoints,
                TotalDeliveriesPeriod: hideTotal ? 0 : totalDeliveriesPeriod,
                PreviousPeriodDeliveries: hideTotal ? 0 : previousDeliveries,
                DeltaPct: hideTotal ? null : deltaPct,
                DeliveredCount: hideDelivered || hideTotal ? 0 : deliveredPeriod,
                FailedCount: hideFailed || hideTotal ? 0 : failedPeriod,
                DeadLetteredCount: hideFailed || hideTotal ? 0 : deadLetteredTotal,
                RetryingCount: hideFailed || hideTotal ? 0 : retryingTotal,
                SuccessRatePct: hideRate || hideAnyVolume ? 0.0 : successRatePct,
                AvgLatencyMs: hideTotal ? 0.0 : avgLatencyMs,
                DailyTrend: dailyTrend,
                TopEndpoints: topEndpoints,
                PerEndpointUsage: perEndpointUsage,
                AutoDisabledIds: autoDisabledIds,
                TotalEventSubscriptions: WebhookDashboardMetricsHelper.IsRestricted(
                    restrictedFields,
                    "events"
                )
                    ? 0
                    : totalEventSubscriptions,
                P95LatencyMs: hideP95 || hideTotal ? 0.0 : p95LatencyMs,
                SuccessRateDeltaPp: hideRate || hideAnyVolume ? null : successRateDeltaPp,
                FailedDeltaPct: hideFailed || hideTotal ? null : failedDeltaPct,
                ActiveEndpointsDelta: null
            )
        );
    }
}
