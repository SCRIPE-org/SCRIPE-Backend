using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  ANALYTICS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetWebhookAnalyticsQueryHandler type.
/// </summary>
public sealed class GetWebhookAnalyticsQueryHandler
    : IRequestHandler<GetWebhookAnalyticsQuery, Result<WebhookAnalyticsResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetWebhookAnalyticsQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<WebhookAnalyticsResponse>> Handle(
        GetWebhookAnalyticsQuery request,
        CancellationToken cancellationToken
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure<WebhookAnalyticsResponse>(
                Error.Validation(
                    "Webhook.InvalidId",
                    _l["entity.invalidId", new { entity = _l.Entity("webhook") }]
                )
            );

        var sub = await _repo.GetByIdAsync(subId.Value, cancellationToken);
        if (
            sub is null
            || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure<WebhookAnalyticsResponse>(
                Error.NotFound("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var toDate = DateTime.UtcNow;
        var fromDate = toDate.AddDays(-request.Days);

        var summary = await _repo.GetAnalyticsSummaryAsync(subId.Value, cancellationToken);
        var dailyStats = await _repo.GetDailyStatsAsync(
            subId.Value,
            fromDate,
            toDate,
            cancellationToken
        );

        var successRate =
            summary.TotalEvents > 0
                ? Math.Round((double)summary.DeliveredEvents / summary.TotalEvents * 100, 1)
                : 0;

        return Result.Success(
            new WebhookAnalyticsResponse(
                SuccessRate: successRate,
                AvgLatencyMs: Math.Round(summary.AvgLatencyMs, 1),
                P95LatencyMs: Math.Round(summary.P95LatencyMs, 1),
                TotalEvents: summary.TotalEvents,
                DeliveredEvents: summary.DeliveredEvents,
                FailedEvents: summary.FailedEvents,
                DeadLetteredCount: summary.DeadLetteredCount,
                RetryingCount: summary.RetryingCount,
                DailyStats: dailyStats
                    .Select(d => new DailyDeliveryStatsDto(
                        Date: d.Date.ToString("yyyy-MM-dd"),
                        Total: d.Total,
                        Delivered: d.Delivered,
                        Failed: d.Failed,
                        AvgLatencyMs: Math.Round(d.AvgLatencyMs, 1)
                    ))
                    .ToList()
            )
        );
    }
}
