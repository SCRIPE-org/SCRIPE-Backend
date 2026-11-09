using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  HEALTH SUMMARY
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetWebhookHealthSummaryQueryHandler type.
/// </summary>
public sealed class GetWebhookHealthSummaryQueryHandler
    : IRequestHandler<GetWebhookHealthSummaryQuery, Result<WebhookHealthSummaryResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly ICurrentUser _currentUser;

    public GetWebhookHealthSummaryQueryHandler(IWebhookRepository repo, ICurrentUser currentUser)
    {
        _repo = repo;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookHealthSummaryResponse>> Handle(
        GetWebhookHealthSummaryQuery request,
        CancellationToken cancellationToken
    )
    {
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var summary = await _repo.GetHealthSummaryAsync(scopeTenantId, cancellationToken);

        return Result.Success(
            new WebhookHealthSummaryResponse(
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
            )
        );
    }
}
