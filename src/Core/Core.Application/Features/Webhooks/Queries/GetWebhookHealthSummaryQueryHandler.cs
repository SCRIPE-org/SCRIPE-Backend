using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  HEALTH SUMMARY
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetWebhookHealthSummaryQueryHandler
    : IQueryHandler<GetWebhookHealthSummaryQuery, WebhookHealthSummaryResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly ICurrentUser _currentUser;

    public GetWebhookHealthSummaryQueryHandler(
        IWebhookRepository repo,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookHealthSummaryResponse>> Handle(
        GetWebhookHealthSummaryQuery request,
        CancellationToken ct
    )
    {
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var summary = await _repo.GetHealthSummaryAsync(scopeTenantId, ct);

        return Result.Success(new WebhookHealthSummaryResponse(
            ActiveEndpoints: summary.ActiveEndpoints,
            DisabledEndpoints: summary.DisabledEndpoints,
            AutoDisabledEndpoints: summary.AutoDisabledEndpoints,
            SystemSuccessRate: Math.Round(summary.SystemSuccessRate, 1),
            Last24hTotal: summary.Last24hTotal,
            Last24hDelivered: summary.Last24hDelivered,
            Last24hFailed: summary.Last24hFailed,
            TotalDeadLettered: summary.TotalDeadLettered,
            TotalRetrying: summary.TotalRetrying,
            AvgLatencyMs: Math.Round(summary.AvgLatencyMs, 1)
        ));
    }
}
