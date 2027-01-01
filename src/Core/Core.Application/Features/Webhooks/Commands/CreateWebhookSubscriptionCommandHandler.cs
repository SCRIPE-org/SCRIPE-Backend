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
    private readonly IWebhookUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly IWebhookSecretProtector _secretProtector;
    private readonly IWebhookEventRegistry? _eventRegistry;
    private readonly IUserReader? _userReader;
    private readonly ILogger<CreateWebhookSubscriptionCommandHandler> _logger;

    public CreateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        IWebhookSecretProtector secretProtector,
        ILogger<CreateWebhookSubscriptionCommandHandler> logger,
        IWebhookEventRegistry? eventRegistry = null,
        IUserReader? userReader = null
    )
    {
        _repo = repo;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _secretProtector =
            secretProtector ?? throw new ArgumentNullException(nameof(secretProtector));
        _logger = logger;
        _eventRegistry = eventRegistry;
        _userReader = userReader;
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

        if (!request.SubscribeAllEvents && (request.Events is null || request.Events.Length == 0))
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.EventsRequired",
                    "At least one event type must be selected."
                )
            );

        // â”€â”€â”€ Scope logic â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // Super User with no tenant â†’ System scope (TenantId = null)
        // User with tenant â†’ Tenant scope
        // Non-user without tenant â†’ blocked
        Guid? resolvedTenantId = ResolveEffectiveTenantId(_currentUser);
        if (resolvedTenantId is null && !_currentUser.IsSystemProtectedUser)
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Forbidden(
                    "Webhook.Unauthorized",
                    "You must be a system protected user or belong to a tenant to create webhooks."
                )
            );

        // Parse scope strictly — never silently downgrade unknown scopes.
        if (!TryParseScope(request.Scope, out var scope))
        {
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidScope",
                    "Invalid webhook scope. Allowed values: tenant_only, tenant_with_children, platform_only, all_tenants."
                )
            );
        }

        // Validate scope permissions
        if (
            resolvedTenantId is null
            && scope != Core.Domain.Enums.WebhookScope.PlatformOnly
            && scope != Core.Domain.Enums.WebhookScope.AllTenants
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidScope",
                    "System users can only create platform or all-tenants webhooks."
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
                "Tenant users can only create tenant-scoped webhooks."
                )
            );

        var eventValidation = request.SubscribeAllEvents
            ? WebhookSubscriptionPolicy.ResolveSubscribeAllEvents(
                resolvedTenantId,
                scope,
                _eventRegistry
            )
            : ValidateAndNormalizeEvents(
                request.Events ?? [],
                resolvedTenantId,
                scope,
                _eventRegistry
            );
        if (eventValidation.IsFailure)
        {
            return Result.Failure<WebhookSubscriptionResponse>(eventValidation.Error);
        }

        if (
            !Core.Domain.Enums.WebhookRetryBackoffStrategyExtensions.TryParseStrict(
                request.RetryBackoffStrategy,
                out var backoffStrategy
            )
        )
        {
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation(
                    "Webhook.InvalidRetryPolicy",
                    "RetryBackoffStrategy must be Exponential, Linear, or Fixed."
                )
            );
        }

        var policyValidation = WebhookSubscriptionPolicy.ValidateDeliveryAndAlertingPolicy(
            request.TimeoutSeconds,
            request.InitialRetryDelaySeconds,
            request.MaxRetryDelaySeconds,
            request.AlertFailureRatePercent,
            request.AlertWindowMinutes
        );
        if (policyValidation.IsFailure)
        {
            return Result.Failure<WebhookSubscriptionResponse>(policyValidation.Error);
        }

        if (
            !WebhookMetadataAllowlist.TryNormalizeTags(
                request.Tags,
                out var normalizedTags,
                out var tagError
            )
        )
        {
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation("Webhook.InvalidTags", tagError ?? "Invalid webhook tags.")
            );
        }

        // Strict Environment parsing (immutable after creation; defaults to Production when omitted).
        var environment = Core.Domain.Enums.WebhookEnvironment.Production;
        if (request.Environment is not null)
        {
            if (
                !Core.Domain.Enums.WebhookEnvironmentExtensions.TryParseStrict(
                    request.Environment,
                    out environment
                )
            )
            {
                return Result.Failure<WebhookSubscriptionResponse>(
                    Error.Validation(
                        "Webhook.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }
        }

        var metadataValidation = ValidateMetadata(
            request.Name,
            request.UseCase,
            request.IconKey,
            request.IconColor
        );
        if (metadataValidation.IsFailure)
        {
            return Result.Failure<WebhookSubscriptionResponse>(metadataValidation.Error);
        }

        var (normalizedName, normalizedUseCase, normalizedIconKey, normalizedIconColor) =
            metadataValidation.Value;

        // OwnerUserId is operational steward metadata only (never grants runtime authority).
        Guid? ownerUserId = null;
        UserSummary? ownerSummary = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var ownerValidation = await ValidateOwnerAsync(
                request.OwnerUserId,
                resolvedTenantId,
                _idEncryption,
                _userReader,
                cancellationToken
            );
            if (ownerValidation.IsFailure)
                return Result.Failure<WebhookSubscriptionResponse>(ownerValidation.Error);

            ownerUserId = ownerValidation.Value.UserId;
            ownerSummary = ownerValidation.Value;
        }
        else if (
            resolvedTenantId.HasValue
            && _currentUser.Id is { } actorId
            && actorId != Guid.Empty
            && _currentUser.ClaimTenantId == resolvedTenantId
        )
        {
            ownerUserId = actorId;
        }

        // Quota check (only for tenant-scoped subscriptions)
        if (resolvedTenantId is not null)
        {
            var maxWebhooks = await _featureChecker.GetLimitAsync(
                resolvedTenantId.Value,
                "Integrations.Webhooks.MaxPerTenant",
                cancellationToken
            );
            if (maxWebhooks < -1)
            {
                return Result.Failure<WebhookSubscriptionResponse>(
                    Error.Validation(
                        "Webhook.QuotaUnavailable",
                        "Unable to verify webhook subscription quota."
                    )
                );
            }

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

        // Auto-generate sc_whsec_ + 64-char hex secret (256-bit entropy); protect at rest before persistence (fail closed).
        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var plaintextSecret =
            WebhookSubscriptionPolicy.SigningSecretPrefix
            + Convert.ToHexStringLower(secretBytes);
        var storedSecret = _secretProtector.Protect(plaintextSecret, resolvedTenantId);

        var subscription = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = resolvedTenantId, // null = System, Guid = Tenant
            Scope = scope,
            Environment = environment,
            Name = normalizedName,
            UseCase = normalizedUseCase,
            IconKey = normalizedIconKey,
            IconColor = normalizedIconColor,
            OwnerUserId = ownerUserId,
            Url = request.Url.Trim(),
            Description = request.Description?.Trim(),
            Events = eventValidation.Value,
            SubscribeAllEvents = request.SubscribeAllEvents,
            Tags = normalizedTags,
            Secret = storedSecret,
            TimeoutSeconds = request.TimeoutSeconds,
            RetryBackoffStrategy = backoffStrategy,
            InitialRetryDelaySeconds = request.InitialRetryDelaySeconds,
            MaxRetryDelaySeconds = request.MaxRetryDelaySeconds,
            DeadLetterEnabled = request.DeadLetterEnabled,
            AlertingEnabled = request.AlertingEnabled,
            AlertFailureRatePercent = request.AlertFailureRatePercent,
            AlertWindowMinutes = request.AlertWindowMinutes,
            MaxRetries = request.MaxRetries,
            MaxConsecutiveFailures = request.MaxConsecutiveFailures,
            IsActive = true,
        };

        await _repo.AddAsync(subscription, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Webhook subscription created: {Id} -> host {Host} ({EventCount} events)",
            subscription.Id,
            GetSafeHost(subscription.Url),
            subscription.Events.Length
        );

        var ownerName = ownerSummary?.Username;
        var ownerEmail =
            ownerSummary is not null && !IsOwnerEmailRestricted(_currentUser)
                ? ownerSummary.Email
                : null;
        var ownerInitials = ownerSummary is not null
            ? WebhookMetadataAllowlist.BuildInitials(ownerSummary.Username)
            : null;

        return Result.Success(
            MapToResponseWithSecret(
                subscription,
                _idEncryption,
                plaintextSecret,
                tenantName: null,
                ownerName,
                ownerEmail,
                ownerInitials
            )
        );
    }

    internal static bool TryParseScope(
        string? rawScope,
        out Core.Domain.Enums.WebhookScope scope
    )
    {
        switch (rawScope?.Trim().ToLowerInvariant())
        {
            case "platform_only":
                scope = Core.Domain.Enums.WebhookScope.PlatformOnly;
                return true;
            case "all_tenants":
                scope = Core.Domain.Enums.WebhookScope.AllTenants;
                return true;
            case "tenant_with_children":
                scope = Core.Domain.Enums.WebhookScope.TenantWithChildren;
                return true;
            case "tenant_only":
                scope = Core.Domain.Enums.WebhookScope.TenantOnly;
                return true;
            default:
                scope = default;
                return false;
        }
    }

    internal static Result<string[]> ValidateAndNormalizeEvents(
        string[] events,
        Guid? resolvedTenantId,
        Core.Domain.Enums.WebhookScope scope,
        IWebhookEventRegistry? eventRegistry
    )
    {
        if (events.Length == 0 || events.Length > 50)
        {
            return Result.Failure<string[]>(
                Error.Validation(
                    "Webhook.InvalidEvent",
                    "Between 1 and 50 webhook event types must be specified."
                )
            );
        }

        Dictionary<string, string>? canonicalCatalog = null;
        if (eventRegistry is not null)
        {
            var catalog = eventRegistry.GetAll();
            if (catalog.Count > 0)
            {
                canonicalCatalog = new Dictionary<string, string>(
                    catalog.Count,
                    StringComparer.OrdinalIgnoreCase
                );
                foreach (var item in catalog)
                {
                    canonicalCatalog.TryAdd(item.Key, item.Key);
                }
            }
        }

        var normalized = new List<string>(events.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in events)
        {
            var trimmed = raw?.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 200)
            {
                return Result.Failure<string[]>(
                    Error.Validation(
                        "Webhook.InvalidEvent",
                        "Each webhook event type must be non-empty and at most 200 characters."
                    )
                );
            }

            if (string.Equals(trimmed, "*", StringComparison.Ordinal))
            {
                var isPlatformScope =
                    resolvedTenantId is null
                    && (
                        scope == Core.Domain.Enums.WebhookScope.PlatformOnly
                        || scope == Core.Domain.Enums.WebhookScope.AllTenants
                    );
                if (!isPlatformScope)
                {
                    return Result.Failure<string[]>(
                        Error.Validation(
                            "Webhook.WildcardForbidden",
                            "Wildcard '*' webhook subscriptions are restricted to platform administrators on platform/all-tenants scopes."
                        )
                    );
                }
            }
            else if (canonicalCatalog is not null)
            {
                if (!canonicalCatalog.TryGetValue(trimmed, out var canonicalKey))
                {
                    return Result.Failure<string[]>(
                        Error.Validation(
                            "Webhook.InvalidEvent",
                            $"Unknown webhook event type '{trimmed}'."
                        )
                    );
                }

                // Canonicalize to exact catalog casing so WebhookRepository's case-sensitive Contains matches.
                trimmed = canonicalKey;
            }

            if (seen.Add(trimmed))
            {
                normalized.Add(trimmed);
            }
        }

        return Result.Success(normalized.ToArray());
    }

    internal static Result<(string? Name, string? UseCase, string? IconKey, string? IconColor)> ValidateMetadata(
        string? name,
        string? useCase,
        string? iconKey,
        string? iconColor
    )
    {
        var normalizedName = WebhookMetadataAllowlist.NormalizeOptional(name);
        if (normalizedName is not null && normalizedName.Length > 100)
        {
            return Result.Failure<(string?, string?, string?, string?)>(
                Error.Validation("Webhook.InvalidMetadata", "Webhook name must be at most 100 characters.")
            );
        }

        var normalizedUseCase = WebhookMetadataAllowlist.NormalizeOptional(useCase);
        if (!WebhookMetadataAllowlist.IsValidUseCase(normalizedUseCase))
        {
            return Result.Failure<(string?, string?, string?, string?)>(
                Error.Validation("Webhook.InvalidMetadata", "Invalid webhook use case.")
            );
        }

        var normalizedIconKey = WebhookMetadataAllowlist.NormalizeOptional(iconKey);
        if (!WebhookMetadataAllowlist.IsValidIconKey(normalizedIconKey))
        {
            return Result.Failure<(string?, string?, string?, string?)>(
                Error.Validation("Webhook.InvalidMetadata", "Invalid webhook icon key.")
            );
        }

        var normalizedIconColor = WebhookMetadataAllowlist.NormalizeOptional(iconColor);
        if (!WebhookMetadataAllowlist.IsValidIconColor(normalizedIconColor))
        {
            return Result.Failure<(string?, string?, string?, string?)>(
                Error.Validation("Webhook.InvalidMetadata", "Invalid webhook icon color.")
            );
        }

        return Result.Success((normalizedName, normalizedUseCase, normalizedIconKey, normalizedIconColor));
    }

    internal static async Task<Result<UserSummary>> ValidateOwnerAsync(
        string encryptedOwnerId,
        Guid? ownerTenantId,
        IIdEncryptionService idEncryption,
        IUserReader? userReader,
        CancellationToken ct
    )
    {
        if (!ownerTenantId.HasValue || ownerTenantId.Value == Guid.Empty)
        {
            return Result.Failure<UserSummary>(
                Error.Validation(
                    "Webhook.InvalidOwner",
                    "Owner assignment requires a tenant-scoped webhook subscription."
                )
            );
        }

        var ownerGuid = idEncryption.TryDecrypt(encryptedOwnerId);
        if (!ownerGuid.HasValue || ownerGuid.Value == Guid.Empty || userReader is null)
        {
            return Result.Failure<UserSummary>(
                Error.Validation("Webhook.InvalidOwner", "Selected owner is not valid for this tenant.")
            );
        }

        var ownerResult = await userReader.GetByIdAsync(ownerTenantId.Value, ownerGuid.Value, ct);
        if (!ownerResult.IsSuccess || ownerResult.Value.TenantId != ownerTenantId.Value)
        {
            return Result.Failure<UserSummary>(
                Error.Validation("Webhook.InvalidOwner", "Selected owner is not valid for this tenant.")
            );
        }

        return ownerResult;
    }

    internal static bool IsOwnerEmailRestricted(ICurrentUser currentUser) =>
        currentUser.RestrictedFields is not null
        && currentUser.RestrictedFields.Any(kvp =>
            (
                string.Equals(kvp.Key, "webhooks", StringComparison.OrdinalIgnoreCase)
                || string.Equals(kvp.Key, "integrations", StringComparison.OrdinalIgnoreCase)
            )
            && kvp.Value is not null
            && kvp.Value.Any(f =>
                string.Equals(f, "ownerEmail", StringComparison.OrdinalIgnoreCase)
                || string.Equals(f, "email", StringComparison.OrdinalIgnoreCase)
                || string.Equals(f, "*", StringComparison.Ordinal)
            )
        );

    internal static string GetSafeHost(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host
            : "invalid-host";

    internal static string GetScope(WebhookSubscription sub) =>
        sub.Scope switch
        {
            Core.Domain.Enums.WebhookScope.PlatformOnly => "platform_only",
            Core.Domain.Enums.WebhookScope.AllTenants => "all_tenants",
            Core.Domain.Enums.WebhookScope.TenantWithChildren => "tenant_with_children",
            _ => "tenant_only",
        };

    /// <summary>
    /// Maps subscription to response with SECRET REDACTED to a fixed sentinel without reading ciphertext.
    /// Use for GET/list/update/toggle endpoints where the secret must never be exposed.
    /// </summary>
    internal static WebhookSubscriptionResponse MapToResponse(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        string? tenantName = null,
        string? ownerName = null,
        string? ownerEmail = null,
        string? ownerInitials = null
    ) =>
        MapToResponseInternal(
            sub,
            enc,
            WebhookSecretMask.RedactedSentinel,
            tenantName,
            ownerName,
            ownerEmail,
            ownerInitials
        );

    /// <summary>
    /// Maps subscription to response with ONE-TIME PLAINTEXT SECRET visible.
    /// Use ONLY for Create and RotateSecret responses immediately from in-memory generation.
    /// </summary>
    internal static WebhookSubscriptionResponse MapToResponseWithSecret(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        string plaintextSecret,
        string? tenantName = null,
        string? ownerName = null,
        string? ownerEmail = null,
        string? ownerInitials = null
    ) =>
        MapToResponseInternal(
            sub,
            enc,
            plaintextSecret,
            tenantName,
            ownerName,
            ownerEmail,
            ownerInitials
        );

    private static WebhookSubscriptionResponse MapToResponseInternal(
        WebhookSubscription sub,
        IIdEncryptionService enc,
        string secretForResponse,
        string? tenantName = null,
        string? ownerName = null,
        string? ownerEmail = null,
        string? ownerInitials = null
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
            Secret: secretForResponse,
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
            ModifiedAt: sub.ModifiedAt,
            Name: sub.Name,
            Environment: sub.Environment.ToString(),
            UseCase: sub.UseCase,
            IconKey: sub.IconKey,
            IconColor: sub.IconColor,
            OwnerUserId: sub.OwnerUserId.HasValue ? enc.Encrypt(sub.OwnerUserId.Value) : null,
            OwnerName: ownerName,
            OwnerEmail: ownerEmail,
            OwnerInitials: ownerInitials,
            TimeoutSeconds: sub.TimeoutSeconds,
            RetryBackoffStrategy: sub.RetryBackoffStrategy.ToString(),
            InitialRetryDelaySeconds: sub.InitialRetryDelaySeconds,
            MaxRetryDelaySeconds: sub.MaxRetryDelaySeconds,
            DeadLetterEnabled: sub.DeadLetterEnabled,
            SubscribeAllEvents: sub.SubscribeAllEvents,
            Tags: sub.Tags ?? [],
            AlertingEnabled: sub.AlertingEnabled,
            AlertFailureRatePercent: sub.AlertFailureRatePercent,
            AlertWindowMinutes: sub.AlertWindowMinutes
        );

    /// <summary>
    /// Verifies the current user has access to the given subscription.
    /// System protected user can access all; tenant users only their own.
    /// </summary>
    internal static Guid? ResolveEffectiveTenantId(ICurrentUser currentUser) =>
        currentUser.ContextTenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;

    internal static bool HasTenantAccess(ICurrentUser currentUser, WebhookSubscription sub)
    {
        Guid? effectiveTenantId = ResolveEffectiveTenantId(currentUser);
        if (currentUser.IsSystemProtectedUser)
        {
            return !effectiveTenantId.HasValue || sub.TenantId == effectiveTenantId.Value;
        }

        // Reject tenantless non-protected users even when sub.TenantId is null (prevents null == null IDOR).
        return effectiveTenantId.HasValue && sub.TenantId == effectiveTenantId.Value;
    }
}
