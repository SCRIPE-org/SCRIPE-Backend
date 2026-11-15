using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â
//  LIST
// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â

/// <summary>
/// Represents the GetWebhookSubscriptionsQueryHandler type.
/// </summary>
public sealed class GetWebhookSubscriptionsQueryHandler
    : IRequestHandler<GetWebhookSubscriptionsQuery, Result<WebhookSubscriptionListResponse>>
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
        CancellationToken cancellationToken
    )
    {
        Guid? resolvedTenantId = Commands
            .CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);
        if (!_currentUser.IsSystemProtectedAdmin && !resolvedTenantId.HasValue)
            return Result.Failure<WebhookSubscriptionListResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected admin or belong to a tenant to list webhooks."
                )
            );

        // Scope visibility: Un-drilled System Protected Admins see all; drilled/tenant callers see only their tenant's webhooks
        Guid? scopeTenantId =
            _currentUser.IsSystemProtectedAdmin && !resolvedTenantId.HasValue
                ? null
                : resolvedTenantId;

        var (items, total) = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            scopeTenantId,
            cancellationToken
        );

        var mapped = items
            .Select(sub => new WebhookSubscriptionListItem(
                Id: _idEncryption.Encrypt(sub.Id),
                Scope: CreateWebhookSubscriptionCommandHandler.GetScope(sub),
                TenantName: null, // Could be resolved if needed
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
