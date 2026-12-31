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
    private readonly IWebhookUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IWebhookEventRegistry? _eventRegistry;

    public UpdateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IWebhookEventRegistry? eventRegistry = null
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _eventRegistry = eventRegistry;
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

        if (request.Url is not null && !WebhookUrlPolicy.IsStructurallyValid(request.Url))
        {
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidUrl",
                    "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
                )
            );
        }

        // Bind scope and wildcard permissions strictly to the subscription's owning tenant boundary,
        // never to the caller's resolved tenant (so a System Protected User cannot escalate a tenant row).
        Guid? ownerTenantId = sub.TenantId;
        var effectiveScope = sub.Scope;

        if (request.Scope is not null)
        {
            if (
                !CreateWebhookSubscriptionCommandHandler.TryParseScope(
                    request.Scope,
                    out var scope
                )
            )
            {
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidScope",
                        "Invalid webhook scope. Allowed values: tenant_only, tenant_with_children, platform_only, all_tenants."
                    )
                );
            }

            if (
                ownerTenantId is null
                && scope != Core.Domain.Enums.WebhookScope.PlatformOnly
                && scope != Core.Domain.Enums.WebhookScope.AllTenants
            )
            {
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidScope",
                        "Platform webhook subscriptions can only use platform_only or all_tenants scope."
                    )
                );
            }

            if (
                ownerTenantId is not null
                && scope != Core.Domain.Enums.WebhookScope.TenantOnly
                && scope != Core.Domain.Enums.WebhookScope.TenantWithChildren
            )
            {
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidScope",
                        "Tenant webhook subscriptions can only use tenant_only or tenant_with_children scope."
                    )
                );
            }

            effectiveScope = scope;
        }

        string[]? validatedEvents = null;
        if (request.Events is not null)
        {
            var eventValidation =
                CreateWebhookSubscriptionCommandHandler.ValidateAndNormalizeEvents(
                    request.Events,
                    ownerTenantId,
                    effectiveScope,
                    _eventRegistry
                );
            if (eventValidation.IsFailure)
            {
                return Result.Failure(eventValidation.Error);
            }

            validatedEvents = eventValidation.Value;
        }
        else if (request.Scope is not null)
        {
            var existingEventValidation =
                CreateWebhookSubscriptionCommandHandler.ValidateAndNormalizeEvents(
                    sub.Events,
                    ownerTenantId,
                    effectiveScope,
                    eventRegistry: null
                );
            if (existingEventValidation.IsFailure)
            {
                return Result.Failure(existingEventValidation.Error);
            }
        }

        // Apply mutations only after all validations succeed to avoid dirtying EF-tracked entities.
        if (request.Url is not null)
            sub.Url = request.Url.Trim();
        if (request.Description is not null)
            sub.Description = request.Description.Trim();
        if (request.MaxRetries.HasValue)
            sub.MaxRetries = request.MaxRetries.Value;
        if (request.MaxConsecutiveFailures.HasValue)
            sub.MaxConsecutiveFailures = request.MaxConsecutiveFailures.Value;
        if (validatedEvents is not null)
            sub.Events = validatedEvents;
        if (request.Scope is not null)
            sub.Scope = effectiveScope;

        await _repo.UpdateAsync(sub, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
