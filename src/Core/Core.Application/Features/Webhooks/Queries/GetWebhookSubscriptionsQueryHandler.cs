using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  LIST
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetWebhookSubscriptionsQueryHandler
    : IQueryHandler<GetWebhookSubscriptionsQuery, WebhookSubscriptionListResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetWebhookSubscriptionsQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<WebhookSubscriptionListResponse>> Handle(
        GetWebhookSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        // Scope visibility: Super Admins see all, Tenant Admins see only their tenant's webhooks
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var (items, total) = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            scopeTenantId,
            ct
        );

        var mapped = items
            .Select(sub => new WebhookSubscriptionListItem(
                Id: _idEncryption.Encrypt(sub.Id),
                Scope: CreateWebhookSubscriptionCommandHandler.GetScope(sub),
                TenantName: null, // Could be resolved if needed
                IncludeChildren: sub.IncludeChildren,
                Url: sub.Url,
                Description: sub.Description,
                Events: sub.Events,
                IsActive: sub.IsActive,
                LastDeliveryAt: sub.LastDeliveryAt,
                LastDeliveryStatus: sub.LastDeliveryStatus,
                TotalDeliveries: sub.TotalDeliveries,
                SuccessfulDeliveries: sub.SuccessfulDeliveries,
                FailedDeliveries: sub.FailedDeliveries,
                SuccessRate: sub.TotalDeliveries > 0
                    ? Math.Round((double)sub.SuccessfulDeliveries / sub.TotalDeliveries * 100, 1)
                    : 0
            ))
            .ToList();

        return Result.Success(
            new WebhookSubscriptionListResponse(
                Items: mapped,
                TotalCount: total,
                Page: request.Page,
                PageSize: request.PageSize
            )
        );
    }
}
