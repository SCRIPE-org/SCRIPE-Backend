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

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  REPLAY SINGLE DEAD LETTER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the ReplayDeadLetterCommandHandler type.
/// </summary>
public sealed class ReplayDeadLetterCommandHandler
    : IRequestHandler<ReplayDeadLetterCommand, Result>
{
    private readonly IWebhookRepository _repo;
    private readonly IWebhookUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ILogger<ReplayDeadLetterCommandHandler> _logger;

    public ReplayDeadLetterCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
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

    public async Task<Result> Handle(
        ReplayDeadLetterCommand request,
        CancellationToken cancellationToken
    )
    {
        var logId = _idEncryption.TryDecrypt(request.LogId);
        if (logId is null)
            return Result.Failure(
                Error.Validation("Webhook.InvalidId", "Invalid delivery log ID.")
            );

        var log = await _repo.GetDeliveryLogByIdAsync(logId.Value, cancellationToken);
        if (log is null)
            return Result.Failure(Error.NotFound("Webhook.LogNotFound", "Delivery log not found."));

        // Tenant isolation: verify the parent subscription belongs to the caller
        var sub = await _repo.GetByIdAsync(log.SubscriptionId, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure(Error.NotFound("Webhook.LogNotFound", "Delivery log not found."));

        if (!sub.IsActive)
            return Result.Failure(
                Error.Conflict(
                    "Webhook.SubscriptionInactive",
                    "Cannot replay deliveries for an inactive webhook subscription. Activate the endpoint first."
                )
            );

        if (!WebhookUrlPolicy.IsStructurallyValid(sub.Url))
            return Result.Failure(
                Error.Validation(
                    "Webhook.InvalidUrl",
                    "Subscription URL fails security policy and cannot be replayed."
                )
            );

        if (log.Status != Core.Domain.Enums.DeliveryStatus.DeadLettered)
            return Result.Failure(
                Error.Conflict(
                    "Webhook.NotDeadLettered",
                    "Only dead-lettered deliveries can be replayed."
                )
            );

        log.Status = Core.Domain.Enums.DeliveryStatus.Retrying;
        log.NextRetryAt = DateTime.UtcNow;
        log.AttemptNumber = 0; // Reset attempt counter for replay

        await _repo.UpdateDeliveryLogAsync(log, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Dead-lettered delivery {LogId} queued for replay", log.Id);
        return Result.Success();
    }
}
