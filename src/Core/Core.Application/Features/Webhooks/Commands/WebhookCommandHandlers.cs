using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Webhooks.Commands;

// ═══════════════════════════════════════════════════════════════
//  CREATE
// ═══════════════════════════════════════════════════════════════

public sealed class CreateWebhookSubscriptionCommandHandler
    : ICommandHandler<CreateWebhookSubscriptionCommand, WebhookSubscriptionResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<CreateWebhookSubscriptionCommandHandler> _logger;

    public CreateWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<CreateWebhookSubscriptionCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        CreateWebhookSubscriptionCommand request,
        CancellationToken ct
    )
    {
        // Validate URL
        if (string.IsNullOrWhiteSpace(request.Url))
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.UrlRequired", "Webhook URL is required.")
            );

        if (
            !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
            || (uri.Scheme != "https" && uri.Scheme != "http")
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.InvalidUrl", "Webhook URL must be a valid HTTP(S) URL.")
            );

        if (request.Events.Length == 0)
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.EventsRequired", "At least one event type must be selected.")
            );

        // ─── Scope logic ─────────────────────────────────────────────
        // Super Admin with no tenant → System scope (TenantId = null)
        // Admin with tenant → Tenant scope
        // Non-admin without tenant → blocked
        if (_currentUser.TenantId is null && !_currentUser.IsSystemProtectedAdmin)
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error(
                    "Webhook.Unauthorized",
                    "You must be a system protected admin or belong to a tenant to create webhooks."
                )
            );

        // Auto-generate 64-char hex secret
        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var secret = Convert.ToHexString(secretBytes).ToLowerInvariant();

        var subscription = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId, // null = System, Guid = Tenant
            IncludeChildren = request.IncludeChildren,
            Url = request.Url.Trim(),
            Description = request.Description?.Trim(),
            Events = request.Events,
            Secret = secret,
            MaxRetries = request.MaxRetries,
            MaxConsecutiveFailures = request.MaxConsecutiveFailures,
            IsActive = true,
        };

        await _repo.AddAsync(subscription, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Webhook subscription created: {Id} → {Url} ({EventCount} events)",
            subscription.Id,
            subscription.Url,
            subscription.Events.Length
        );

        return Result.Success(MapToResponseWithSecret(subscription, _idEncryption));
    }

    internal static string GetScope(WebhookSubscription sub) =>
        sub.TenantId is null ? "system"
        : sub.IncludeChildren ? "hierarchy"
        : "tenant";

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
            IncludeChildren: sub.IncludeChildren,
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
    internal static bool HasTenantAccess(ICurrentUser currentUser, WebhookSubscription sub) =>
        currentUser.IsSystemProtectedAdmin || sub.TenantId == currentUser.TenantId;
}

// ═══════════════════════════════════════════════════════════════
//  UPDATE
// ═══════════════════════════════════════════════════════════════

public sealed class UpdateWebhookSubscriptionCommandHandler
    : ICommandHandler<UpdateWebhookSubscriptionCommand>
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

    public async Task<Result> Handle(UpdateWebhookSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid webhook ID."));

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.NotFound", _l.NotFound("webhook")));

        if (request.Url is not null)
            sub.Url = request.Url.Trim();
        if (request.Description is not null)
            sub.Description = request.Description.Trim();
        if (request.Events is not null)
            sub.Events = request.Events;
        if (request.MaxRetries.HasValue)
            sub.MaxRetries = request.MaxRetries.Value;
        if (request.MaxConsecutiveFailures.HasValue)
            sub.MaxConsecutiveFailures = request.MaxConsecutiveFailures.Value;
        if (request.IncludeChildren.HasValue)
            sub.IncludeChildren = request.IncludeChildren.Value;

        await _repo.UpdateAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  DELETE
// ═══════════════════════════════════════════════════════════════

public sealed class DeleteWebhookSubscriptionCommandHandler
    : ICommandHandler<DeleteWebhookSubscriptionCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DeleteWebhookSubscriptionCommandHandler(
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

    public async Task<Result> Handle(DeleteWebhookSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid webhook ID."));

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.NotFound", _l.NotFound("webhook")));

        await _repo.DeleteAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  TOGGLE
// ═══════════════════════════════════════════════════════════════

public sealed class ToggleWebhookSubscriptionCommandHandler
    : ICommandHandler<ToggleWebhookSubscriptionCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ToggleWebhookSubscriptionCommandHandler> _logger;

    public ToggleWebhookSubscriptionCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ToggleWebhookSubscriptionCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(ToggleWebhookSubscriptionCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid webhook ID."));

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.NotFound", _l.NotFound("webhook")));

        sub.IsActive = !sub.IsActive;

        // Reset consecutive failures when re-activating
        if (sub.IsActive)
        {
            sub.ConsecutiveFailures = 0;
            sub.LastDeliveryStatus = null;
        }

        await _repo.UpdateAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Webhook {Id} toggled to {Status}",
            sub.Id,
            sub.IsActive ? "Active" : "Inactive"
        );

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  ROTATE SECRET
// ═══════════════════════════════════════════════════════════════

public sealed class RotateWebhookSecretCommandHandler
    : ICommandHandler<RotateWebhookSecretCommand, WebhookSubscriptionResponse>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<RotateWebhookSecretCommandHandler> _logger;

    public RotateWebhookSecretCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<RotateWebhookSecretCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        RotateWebhookSecretCommand request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<WebhookSubscriptionResponse>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        // Move current secret to previous (24h grace period)
        sub.PreviousSecret = sub.Secret;
        sub.PreviousSecretExpiresAt = DateTime.UtcNow.AddHours(24);

        // Generate new 64-char hex secret
        var newSecretBytes = RandomNumberGenerator.GetBytes(32);
        sub.Secret = Convert.ToHexString(newSecretBytes).ToLowerInvariant();

        await _repo.UpdateAsync(sub, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Webhook {Id} secret rotated. Old secret valid until {ExpiresAt}",
            sub.Id,
            sub.PreviousSecretExpiresAt
        );

        // Return with FULL secret visible (user needs the new secret)
        return Result.Success(
            CreateWebhookSubscriptionCommandHandler.MapToResponseWithSecret(sub, _idEncryption)
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  TEST PING
// ═══════════════════════════════════════════════════════════════

public sealed class TestWebhookSubscriptionCommandHandler
    : ICommandHandler<
        TestWebhookSubscriptionCommand,
        Core.Application.Abstractions.WebhookTestResult
    >
{
    private readonly IWebhookService _webhookService;
    private readonly IWebhookRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public TestWebhookSubscriptionCommandHandler(
        IWebhookService webhookService,
        IWebhookRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _webhookService = webhookService;
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<Core.Application.Abstractions.WebhookTestResult>> Handle(
        TestWebhookSubscriptionCommand request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                new Error("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure<Core.Application.Abstractions.WebhookTestResult>(
                new Error("Webhook.NotFound", _l.NotFound("webhook"))
            );

        var result = await _webhookService.TestAsync(sub.Id, ct);
        return Result.Success(result);
    }
}

// ═══════════════════════════════════════════════════════════════
//  REPLAY SINGLE DEAD LETTER
// ═══════════════════════════════════════════════════════════════

public sealed class ReplayDeadLetterCommandHandler
    : ICommandHandler<ReplayDeadLetterCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ReplayDeadLetterCommandHandler> _logger;

    public ReplayDeadLetterCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ReplayDeadLetterCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(ReplayDeadLetterCommand request, CancellationToken ct)
    {
        var logId = _idEncryption.TryDecrypt(request.LogId);
        if (logId is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid delivery log ID."));

        var log = await _repo.GetDeliveryLogByIdAsync(logId.Value, ct);
        if (log is null)
            return Result.Failure(new Error("Webhook.LogNotFound", "Delivery log not found."));

        // Tenant isolation: verify the parent subscription belongs to the caller
        var sub = await _repo.GetByIdAsync(log.SubscriptionId, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.LogNotFound", "Delivery log not found."));

        if (log.Status != Core.Domain.Enums.DeliveryStatus.DeadLettered)
            return Result.Failure(new Error("Webhook.NotDeadLettered", "Only dead-lettered deliveries can be replayed."));

        log.Status = Core.Domain.Enums.DeliveryStatus.Retrying;
        log.NextRetryAt = DateTime.UtcNow;
        log.AttemptNumber = 0; // Reset attempt counter for replay

        await _repo.UpdateDeliveryLogAsync(log, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Dead-lettered delivery {LogId} queued for replay", log.Id);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  REPLAY ALL DEAD LETTERS FOR A SUBSCRIPTION
// ═══════════════════════════════════════════════════════════════

public sealed class ReplayAllDeadLettersCommandHandler
    : ICommandHandler<ReplayAllDeadLettersCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ReplayAllDeadLettersCommandHandler> _logger;

    /// <summary>
    /// Maximum number of dead letters to replay per request.
    /// Prevents burst-load abuse on the target server.
    /// </summary>
    private const int MaxReplayBatchSize = 100;

    public ReplayAllDeadLettersCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<ReplayAllDeadLettersCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(ReplayAllDeadLettersCommand request, CancellationToken ct)
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure(new Error("Webhook.InvalidId", "Invalid subscription ID."));

        var sub = await _repo.GetByIdAsync(subId.Value, ct);
        if (sub is null || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub))
            return Result.Failure(new Error("Webhook.NotFound", _l.NotFound("webhook")));

        var allDeadLetters = await _repo.GetAllDeadLettersAsync(subId.Value, ct);
        if (allDeadLetters.Count == 0)
            return Result.Failure(new Error("Webhook.NoDeadLetters", "No dead-lettered deliveries to replay."));

        // LOW-05: Cap replay batch to prevent burst abuse
        var deadLetters = allDeadLetters.Take(MaxReplayBatchSize).ToList();

        foreach (var log in deadLetters)
        {
            log.Status = Core.Domain.Enums.DeliveryStatus.Retrying;
            log.NextRetryAt = DateTime.UtcNow;
            log.AttemptNumber = 0;
            await _repo.UpdateDeliveryLogAsync(log, ct);
        }

        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Replayed {Count}/{Total} dead-lettered deliveries for subscription {SubId}",
            deadLetters.Count, allDeadLetters.Count, subId.Value
        );

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  BULK TOGGLE
// ═══════════════════════════════════════════════════════════════

public sealed class BulkToggleWebhooksCommandHandler
    : ICommandHandler<BulkToggleWebhooksCommand>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<BulkToggleWebhooksCommandHandler> _logger;

    public BulkToggleWebhooksCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        ICurrentUser currentUser,
        ILogger<BulkToggleWebhooksCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result> Handle(BulkToggleWebhooksCommand request, CancellationToken ct)
    {
        // Scope: Super Admin toggles all, Tenant Admin toggles only their tenant
        Guid? scopeTenantId = _currentUser.IsSystemProtectedAdmin ? null : _currentUser.TenantId;

        var subscriptions = await _repo.GetAllByTenantAsync(scopeTenantId, ct);

        foreach (var sub in subscriptions)
        {
            sub.IsActive = request.IsActive;
            if (request.IsActive)
            {
                sub.ConsecutiveFailures = 0;
                sub.LastDeliveryStatus = null;
            }
            await _repo.UpdateAsync(sub, ct);
        }

        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Bulk toggled {Count} webhooks to {Status} (scope: {Scope})",
            subscriptions.Count,
            request.IsActive ? "Active" : "Inactive",
            scopeTenantId?.ToString() ?? "system"
        );

        return Result.Success();
    }
}
