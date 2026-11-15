using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
// WebhookUrlPolicy lives directly in Core.Application.Features.Webhooks; a nested
// namespace does not automatically see its parent's members in C#.
using Core.Application.Features.Webhooks;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Webhooks.Commands;

// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â
//  CREATE
// Ã¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•ÂÃ¢•Â

/// <summary>
/// Represents the CreateWebhookSubscriptionCommandHandler type.
/// </summary>
public sealed class CreateWebhookSubscriptionCommandHandler
    : IRequestHandler<CreateWebhookSubscriptionCommand, Result<WebhookSubscriptionResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILogger<CreateWebhookSubscriptionCommandHandler> _logger;

    public CreateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ILogger<CreateWebhookSubscriptionCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _logger = logger;
    }

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        CreateWebhookSubscriptionCommand request,
        CancellationToken cancellationToken
    )
    {
        // Validate URL
        if (string.IsNullOrWhiteSpace(request.Url))
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation("Webhook.UrlRequired", "Webhook URL is required.")
            );

        if (!WebhookUrlPolicy.IsStructurallyValid(request.Url))
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidUrl",
                    "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
                )
            );

        if (request.Events.Length == 0)
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.EventsRequired",
                    "At least one event type must be selected."
                )
            );

        // â”€â”€â”€ Scope logic â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Super Admin with no tenant â†’ System scope (TenantId = null)
        // Admin with tenant â†’ Tenant scope
        // Non-admin without tenant â†’ blocked
        Guid? resolvedTenantId = ResolveEffectiveTenantId(_currentUser);
        if (resolvedTenantId is null && !_currentUser.IsSystemProtectedAdmin)
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected admin or belong to a tenant to create webhooks."
                )
            );

        // Parse scope
        var scope = request.Scope.ToLowerInvariant() switch
        {
            "platform_only" => Core.Domain.Enums.WebhookScope.PlatformOnly,
            "all_tenants" => Core.Domain.Enums.WebhookScope.AllTenants,
            "tenant_with_children" => Core.Domain.Enums.WebhookScope.TenantWithChildren,
            _ => Core.Domain.Enums.WebhookScope.TenantOnly,
        };

        // Validate scope permissions
        if (
            resolvedTenantId is null
            && scope != Core.Domain.Enums.WebhookScope.PlatformOnly
            && scope != Core.Domain.Enums.WebhookScope.AllTenants
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidScope",
                    "System admins can only create platform or all-tenants webhooks."
                )
            );

        if (
            resolvedTenantId is not null
            && scope != Core.Domain.Enums.WebhookScope.TenantOnly
            && scope != Core.Domain.Enums.WebhookScope.TenantWithChildren
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidScope",
                    "Tenant admins can only create tenant-scoped webhooks."
                )
            );

        // Quota check (only for tenant-scoped subscriptions)
        if (resolvedTenantId is not null)
        {
            var maxWebhooks = await _featureChecker.GetLimitAsync(
                resolvedTenantId.Value,
                "Integrations.Webhooks.MaxPerTenant",
                cancellationToken
            );
            if (maxWebhooks >= 0) // -1 = unlimited
            {
                var (_, currentCount) = await _repo.GetPagedAsync(
                    1,
                    1,
                    isActive: true,
                    scopeTenantId: resolvedTenantId.Value,
                    ct: cancellationToken
                );
                if (currentCount >= maxWebhooks)
                {
                    return Result.Failure<WebhookSubscriptionResponse>(
                        Error.Validation(
                            "Webhook.QuotaExceeded",
                            $"Maximum active webhook subscriptions limit reached ({maxWebhooks})."
                        )
                    );
                }
            }
        }

        // Auto-generate 64-char hex secret
        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var secret = Convert.ToHexString(secretBytes).ToLowerInvariant();

        var subscription = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId, // null = System, Guid = Tenant
            Scope = scope,
            Url = request.Url.Trim(),
            Description = request.Description?.Trim(),
            Events = request.Events,
            Secret = secret,
            MaxRetries = request.MaxRetries,
            MaxConsecutiveFailures = request.MaxConsecutiveFailures,
            IsActive = true,
        };

        await _repo.AddAsync(subscription, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Webhook subscription created: {Id} â†’ {Url} ({EventCount} events)",
            subscription.Id,
            subscription.Url,
            subscription.Events.Length
        );

        return Result.Success(MapToResponseWithSecret(subscription, _idEncryption));
    }

    internal static string GetScope(WebhookSubscription sub) =>
        sub.Scope switch
        {
            Core.Domain.Enums.WebhookScope.PlatformOnly => "platform_only",
            Core.Domain.Enums.WebhookScope.AllTenants => "all_tenants",
            Core.Domain.Enums.WebhookScope.TenantWithChildren => "tenant_with_children",
            _ => "tenant_only",
        };

    /// <summary>
    /// Maps subscription to response with SECRET MASKED.
    /// Use for GET/detail endpoints where secret should not be visible.
    /// </summary>
    internal static WebhookSubscriptionResponse MapToResponse(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        string? tenantName = null
    ) => MapToResponseInternal(sub, enc, maskSecret: true, tenantName);

    /// <summary>
    /// Maps subscription to response with FULL SECRET visible.
    /// Use ONLY for Create and RotateSecret responses.
    /// </summary>
    internal static WebhookSubscriptionResponse MapToResponseWithSecret(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        string? tenantName = null
    ) => MapToResponseInternal(sub, enc, maskSecret: false, tenantName);

    private static WebhookSubscriptionResponse MapToResponseInternal(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        bool maskSecret,
        string? tenantName = null
    ) =>
        new(
            Id: enc.Encrypt(sub.Id),
            Scope: GetScope(sub),
            TenantId: sub.TenantId?.ToString(),
            TenantName: tenantName,
            Url: sub.Url,
            Description: sub.Description,
            Events: sub.Events,
            IsActive: sub.IsActive,
            Secret: maskSecret
                ? $"****{sub.Secret[Math.Max(0, sub.Secret.Length - 8)..]}" // Last 8 chars only
                : sub.Secret,
            HasPreviousSecret: sub.PreviousSecret is not null
                && sub.PreviousSecretExpiresAt > DateTime.UtcNow,
            PreviousSecretExpiresAt: sub.PreviousSecretExpiresAt,
            MaxRetries: sub.MaxRetries,
            ConsecutiveFailures: sub.ConsecutiveFailures,
            MaxConsecutiveFailures: sub.MaxConsecutiveFailures,
            LastDeliveryAt: sub.LastDeliveryAt,
            LastDeliveryStatus: sub.LastDeliveryStatus,
            TotalDeliveries: sub.TotalDeliveries,
            SuccessfulDeliveries: sub.SuccessfulDeliveries,
            FailedDeliveries: sub.FailedDeliveries,
            SuccessRate: sub.TotalDeliveries > 0
                ? Math.Round((double)sub.SuccessfulDeliveries / sub.TotalDeliveries * 100, 1)
                : 0,
            CreatedAt: sub.CreatedAt,
            ModifiedAt: sub.ModifiedAt
        );

    /// <summary>
    /// Verifies the current user has access to the given subscription.
    /// System protected admin can access all; tenant admins only their own.
    /// </summary>
    internal static Guid? ResolveEffectiveTenantId(ICurrentUser currentUser) =>
        currentUser.ContextTenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;

    internal static bool HasTenantAccess(ICurrentUser currentUser, WebhookSubscription sub)
    {
        Guid? effectiveTenantId = ResolveEffectiveTenantId(currentUser);
        if (currentUser.IsSystemProtectedAdmin)
        {
            return !effectiveTenantId.HasValue || sub.TenantId == effectiveTenantId.Value;
        }

        // Reject tenantless non-protected admins even when sub.TenantId is null (prevents null == null IDOR).
        return effectiveTenantId.HasValue && sub.TenantId == effectiveTenantId.Value;
    }
}
