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
    private readonly IUserReader? _userReader;
    private readonly IAuditService? _auditService;

    public UpdateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IWebhookEventRegistry? eventRegistry = null,
        IUserReader? userReader = null,
        IAuditService? auditService = null
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _eventRegistry = eventRegistry;
        _userReader = userReader;
        _auditService = auditService;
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

        var effectiveSubscribeAllEvents = request.SubscribeAllEvents ?? sub.SubscribeAllEvents;
        string[]? validatedEvents = null;
        if (request.SubscribeAllEvents == true)
        {
            var catalogValidation = WebhookSubscriptionPolicy.ResolveSubscribeAllEvents(
                ownerTenantId,
                effectiveScope,
                _eventRegistry
            );
            if (catalogValidation.IsFailure)
                return Result.Failure(catalogValidation.Error);

            validatedEvents = catalogValidation.Value;
        }
        else if (request.Events is not null)
        {
            var eventValidation =
                CreateWebhookSubscriptionCommandHandler.ValidateAndNormalizeEvents(
                    request.Events,
                    ownerTenantId,
                    effectiveScope,
                    _eventRegistry
                );
            if (eventValidation.IsFailure)
                return Result.Failure(eventValidation.Error);

            validatedEvents = eventValidation.Value;
        }
        else if (request.Scope is not null)
        {
            if (effectiveSubscribeAllEvents)
            {
                var catalogValidation = WebhookSubscriptionPolicy.ResolveSubscribeAllEvents(
                    ownerTenantId,
                    effectiveScope,
                    _eventRegistry
                );
                if (catalogValidation.IsFailure)
                    return Result.Failure(catalogValidation.Error);

                validatedEvents = catalogValidation.Value;
            }
            else
            {
                var existingEventValidation =
                    CreateWebhookSubscriptionCommandHandler.ValidateAndNormalizeEvents(
                        sub.Events,
                        ownerTenantId,
                        effectiveScope,
                        eventRegistry: null
                    );
                if (existingEventValidation.IsFailure)
                    return Result.Failure(existingEventValidation.Error);
            }
        }

        // Validate delivery policy, retry backoff, alerting, and tags before mutating tracked entity.
        var nextBackoffStrategy = sub.RetryBackoffStrategy;
        if (request.RetryBackoffStrategy is not null)
        {
            if (
                !Core.Domain.Enums.WebhookRetryBackoffStrategyExtensions.TryParseStrict(
                    request.RetryBackoffStrategy,
                    out nextBackoffStrategy
                )
            )
            {
                return Result.Failure(
                    Error.Validation(
                        "Webhook.InvalidRetryPolicy",
                        "RetryBackoffStrategy must be Exponential, Linear, or Fixed."
                    )
                );
            }
        }

        var nextTimeoutSeconds = request.TimeoutSeconds ?? sub.TimeoutSeconds;
        var nextInitialDelay = request.InitialRetryDelaySeconds ?? sub.InitialRetryDelaySeconds;
        var nextMaxDelay = request.MaxRetryDelaySeconds ?? sub.MaxRetryDelaySeconds;
        var nextDeadLetterEnabled = request.DeadLetterEnabled ?? sub.DeadLetterEnabled;
        var nextMaxRetries = request.MaxRetries ?? sub.MaxRetries;
        var nextMaxConsecutiveFailures =
            request.MaxConsecutiveFailures ?? sub.MaxConsecutiveFailures;
        var nextAlertingEnabled = request.AlertingEnabled ?? sub.AlertingEnabled;
        var nextAlertFailureRate = request.AlertFailureRatePercent ?? sub.AlertFailureRatePercent;
        var nextAlertWindow = request.AlertWindowMinutes ?? sub.AlertWindowMinutes;

        var policyValidation = WebhookSubscriptionPolicy.ValidateDeliveryAndAlertingPolicy(
            nextTimeoutSeconds,
            nextInitialDelay,
            nextMaxDelay,
            nextAlertFailureRate,
            nextAlertWindow
        );
        if (policyValidation.IsFailure)
            return Result.Failure(policyValidation.Error);

        string[]? normalizedTags = null;
        if (request.Tags is not null)
        {
            if (
                !WebhookMetadataAllowlist.TryNormalizeTags(
                    request.Tags,
                    out normalizedTags,
                    out var tagError
                )
            )
            {
                return Result.Failure(
                    Error.Validation("Webhook.InvalidTags", tagError ?? "Invalid webhook tags.")
                );
            }
        }

        // Validate optional flagship metadata before mutating tracked entity.
        var metadataValidation = CreateWebhookSubscriptionCommandHandler.ValidateMetadata(
            request.Name,
            request.UseCase,
            request.IconKey,
            request.IconColor
        );
        if (metadataValidation.IsFailure)
        {
            return Result.Failure(metadataValidation.Error);
        }

        var (normalizedName, normalizedUseCase, normalizedIconKey, normalizedIconColor) =
            metadataValidation.Value;

        Guid? newOwnerUserId = sub.OwnerUserId;
        var ownerSupplied = request.OwnerUserId is not null;
        if (ownerSupplied)
        {
            if (string.IsNullOrWhiteSpace(request.OwnerUserId))
            {
                newOwnerUserId = null;
            }
            else
            {
                var ownerValidation =
                    await CreateWebhookSubscriptionCommandHandler.ValidateOwnerAsync(
                        request.OwnerUserId,
                        ownerTenantId,
                        _idEncryption,
                        _userReader,
                        cancellationToken
                    );
                if (ownerValidation.IsFailure)
                    return Result.Failure(ownerValidation.Error);

                newOwnerUserId = ownerValidation.Value.UserId;
            }
        }

        var previousOwnerUserId = sub.OwnerUserId;
        var ownerChanged = ownerSupplied && newOwnerUserId != previousOwnerUserId;

        var changedPolicyProps = new List<string>();
        if (nextTimeoutSeconds != sub.TimeoutSeconds)
            changedPolicyProps.Add(nameof(WebhookSubscription.TimeoutSeconds));
        if (nextBackoffStrategy != sub.RetryBackoffStrategy)
            changedPolicyProps.Add(nameof(WebhookSubscription.RetryBackoffStrategy));
        if (nextInitialDelay != sub.InitialRetryDelaySeconds)
            changedPolicyProps.Add(nameof(WebhookSubscription.InitialRetryDelaySeconds));
        if (nextMaxDelay != sub.MaxRetryDelaySeconds)
            changedPolicyProps.Add(nameof(WebhookSubscription.MaxRetryDelaySeconds));
        if (nextDeadLetterEnabled != sub.DeadLetterEnabled)
            changedPolicyProps.Add(nameof(WebhookSubscription.DeadLetterEnabled));
        if (nextMaxRetries != sub.MaxRetries)
            changedPolicyProps.Add(nameof(WebhookSubscription.MaxRetries));
        if (nextMaxConsecutiveFailures != sub.MaxConsecutiveFailures)
            changedPolicyProps.Add(nameof(WebhookSubscription.MaxConsecutiveFailures));
        var previousRetrySnapshot =
            changedPolicyProps.Count > 0
                ? WebhookSubscriptionPolicy.FormatRetryPolicySnapshot(sub)
                : null;

        // Apply mutations only after all validations succeed to avoid dirtying EF-tracked entities.
        if (request.Url is not null)
            sub.Url = request.Url.Trim();
        if (request.Description is not null)
            sub.Description = request.Description.Trim();
        if (request.Name is not null)
            sub.Name = normalizedName;
        if (request.UseCase is not null)
            sub.UseCase = normalizedUseCase;
        if (request.IconKey is not null)
            sub.IconKey = normalizedIconKey;
        if (request.IconColor is not null)
            sub.IconColor = normalizedIconColor;
        if (ownerSupplied)
            sub.OwnerUserId = newOwnerUserId;
        if (request.MaxRetries.HasValue)
            sub.MaxRetries = nextMaxRetries;
        if (request.MaxConsecutiveFailures.HasValue)
            sub.MaxConsecutiveFailures = nextMaxConsecutiveFailures;
        if (request.TimeoutSeconds.HasValue)
            sub.TimeoutSeconds = nextTimeoutSeconds;
        if (request.RetryBackoffStrategy is not null)
            sub.RetryBackoffStrategy = nextBackoffStrategy;
        if (request.InitialRetryDelaySeconds.HasValue)
            sub.InitialRetryDelaySeconds = nextInitialDelay;
        if (request.MaxRetryDelaySeconds.HasValue)
            sub.MaxRetryDelaySeconds = nextMaxDelay;
        if (request.DeadLetterEnabled.HasValue)
            sub.DeadLetterEnabled = nextDeadLetterEnabled;
        if (request.SubscribeAllEvents.HasValue)
            sub.SubscribeAllEvents = effectiveSubscribeAllEvents;
        if (normalizedTags is not null)
            sub.Tags = normalizedTags;
        if (request.AlertingEnabled.HasValue)
            sub.AlertingEnabled = nextAlertingEnabled;
        if (request.AlertFailureRatePercent.HasValue)
            sub.AlertFailureRatePercent = nextAlertFailureRate;
        if (request.AlertWindowMinutes.HasValue)
            sub.AlertWindowMinutes = nextAlertWindow;
        if (validatedEvents is not null)
            sub.Events = validatedEvents;
        if (request.Scope is not null)
            sub.Scope = effectiveScope;

        await _repo.UpdateAsync(sub, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        if (changedPolicyProps.Count > 0 && _auditService is not null)
        {
            await _auditService.LogEntityChangeAsync(
                eventType: "Webhook.RetryPolicyUpdated",
                entityType: nameof(WebhookSubscription),
                entityId: sub.Id.ToString("D"),
                oldValues: previousRetrySnapshot,
                newValues: WebhookSubscriptionPolicy.FormatRetryPolicySnapshot(sub),
                changedProperties: string.Join(',', changedPolicyProps),
                ct: cancellationToken
            );
        }

        if (ownerChanged && _auditService is not null)
        {
            await _auditService.LogEntityChangeAsync(
                eventType: "Webhook.OwnerTransferred",
                entityType: nameof(WebhookSubscription),
                entityId: sub.Id.ToString("D"),
                oldValues: previousOwnerUserId.HasValue
                    ? _idEncryption.Encrypt(previousOwnerUserId.Value)
                    : null,
                newValues: newOwnerUserId.HasValue
                    ? _idEncryption.Encrypt(newOwnerUserId.Value)
                    : null,
                changedProperties: nameof(WebhookSubscription.OwnerUserId),
                ct: cancellationToken
            );
        }

        return Result.Success();
    }
}
