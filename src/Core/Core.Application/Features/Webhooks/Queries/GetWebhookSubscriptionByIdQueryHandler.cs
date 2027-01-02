using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Features.Webhooks.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Core.Application.Features.Webhooks.Queries;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  DETAIL
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the GetWebhookSubscriptionByIdQueryHandler type.
/// </summary>
public sealed class GetWebhookSubscriptionByIdQueryHandler
    : IRequestHandler<GetWebhookSubscriptionByIdQuery, Result<WebhookSubscriptionResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IUserReader? _userReader;

    public GetWebhookSubscriptionByIdQueryHandler(
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IUserReader? userReader = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _userReader = userReader;
    }

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        GetWebhookSubscriptionByIdQuery request,
        CancellationToken cancellationToken
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidId",
                    _l["entity.invalidId", new { entity = _l.Entity("webhook") }]
                )
            );

        var sub = await _repo.GetByIdAsync(id.Value, cancellationToken);
        if (
            sub is null
            || !Commands.CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.NotFound("Webhook.NotFound", _l.NotFound("webhook"))
            );

        string? ownerName = null;
        string? ownerEmail = null;
        string? ownerInitials = null;
        if (_userReader is not null && sub.OwnerUserId.HasValue && sub.TenantId.HasValue)
        {
            var ownerResult = await _userReader.GetByIdAsync(
                sub.TenantId.Value,
                sub.OwnerUserId.Value,
                cancellationToken
            );
            if (ownerResult.IsSuccess && ownerResult.Value.TenantId == sub.TenantId.Value)
            {
                ownerName = ownerResult.Value.Username;
                ownerInitials = WebhookMetadataAllowlist.BuildInitials(ownerResult.Value.Username);
                if (!CreateWebhookSubscriptionCommandHandler.IsOwnerEmailRestricted(_currentUser))
                {
                    ownerEmail = ownerResult.Value.Email;
                }
            }
        }

        return Result.Success(
            Commands.CreateWebhookSubscriptionCommandHandler.MapToResponse(
                sub,
                _idEncryption,
                tenantName: null,
                ownerName,
                ownerEmail,
                ownerInitials
            )
        );
    }
}
