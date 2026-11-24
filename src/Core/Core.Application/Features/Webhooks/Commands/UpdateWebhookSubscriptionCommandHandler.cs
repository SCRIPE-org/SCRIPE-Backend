using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Webhooks.Commands;

// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â
//  UPDATE
// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â

/// <summary>
/// Represents the UpdateWebhookSubscriptionCommandHandler type.
/// </summary>
public sealed class UpdateWebhookSubscriptionCommandHandler
    : IRequestHandler<UpdateWebhookSubscriptionCommand, Result>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(
        UpdateWebhookSubscriptionCommand request,
        CancellationToken cancellationToken
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure(Error.Validation("Webhook.InvalidId", "Invalid webhook ID."));

        var sub = await _repo.GetByIdAsync(id.Value, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure(Error.NotFound("Webhook.NotFound", _l.NotFound("webhook")));

        if (request.Url is not null)
        {
            if (!WebhookUrlPolicy.IsStructurallyValid(request.Url))
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidUrl",
                        "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
                    )
                );

            sub.Url = request.Url.Trim();
        }
        if (request.Description is not null)
            sub.Description = request.Description.Trim();
        if (request.Events is not null)
            sub.Events = request.Events;
        if (request.MaxRetries.HasValue)
            sub.MaxRetries = request.MaxRetries.Value;
        if (request.MaxConsecutiveFailures.HasValue)
            sub.MaxConsecutiveFailures = request.MaxConsecutiveFailures.Value;

        if (request.Scope is not null)
        {
            var scope = request.Scope.ToLowerInvariant() switch
            {
                "platform_only" => Core.Domain.Enums.WebhookScope.PlatformOnly,
                "all_tenants" => Core.Domain.Enums.WebhookScope.AllTenants,
                "tenant_with_children" => Core.Domain.Enums.WebhookScope.TenantWithChildren,
                _ => Core.Domain.Enums.WebhookScope.TenantOnly,
            };

            Guid? resolvedTenantId =
                CreateWebhookSubscriptionCommandHandler.ResolveEffectiveTenantId(_currentUser);

            // Validate scope permissions
            if (
                resolvedTenantId is null
                && scope != Core.Domain.Enums.WebhookScope.PlatformOnly
                && scope != Core.Domain.Enums.WebhookScope.AllTenants
            )
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidScope",
                        "System admins can only update to platform or all-tenants webhooks."
                    )
                );

            if (
                resolvedTenantId is not null
                && scope != Core.Domain.Enums.WebhookScope.TenantOnly
                && scope != Core.Domain.Enums.WebhookScope.TenantWithChildren
            )
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidScope",
                        "Tenant admins can only update to tenant-scoped webhooks."
                    )
                );

            sub.Scope = scope;
        }

        await _repo.UpdateAsync(sub, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
