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
//  REPLAY ALL DEAD LETTERS FOR A SUBSCRIPTION
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the ReplayAllDeadLettersCommandHandler type.
/// </summary>
public sealed class ReplayAllDeadLettersCommandHandler
    : IRequestHandler<ReplayAllDeadLettersCommand, Result>
{
    private readonly IWebhookRepository _repo;
    private readonly IWebhookUnitOfWork _uow;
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
        IWebhookUnitOfWork uow,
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

    public async Task<Result> Handle(
        ReplayAllDeadLettersCommand request,
        CancellationToken cancellationToken
    )
    {
        var subId = _idEncryption.TryDecrypt(request.SubscriptionId);
        if (subId is null)
            return Result.Failure(
                Error.Validation("Webhook.InvalidId", "Invalid subscription ID.")
            );

        var sub = await _repo.GetByIdAsync(subId.Value, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure(Error.NotFound("Webhook.NotFound", _l.NotFound("webhook")));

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

        var allDeadLetters = await _repo.GetAllDeadLettersAsync(subId.Value, cancellationToken);
        if (allDeadLetters.Count == 0)
            return Result.Failure(
                Error.Conflict("Webhook.NoDeadLetters", "No dead-lettered deliveries to replay.")
            );

        // LOW-05: Cap replay batch to prevent burst abuse
        var deadLetters = allDeadLetters.Take(MaxReplayBatchSize).ToList();

        foreach (var log in deadLetters)
        {
            log.Status = Core.Domain.Enums.DeliveryStatus.Retrying;
            log.NextRetryAt = DateTime.UtcNow;
            log.AttemptNumber = 0;
            await _repo.UpdateDeliveryLogAsync(log, cancellationToken);
        }

        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Replayed {Count}/{Total} dead-lettered deliveries for subscription {SubId}",
            deadLetters.Count,
            allDeadLetters.Count,
            subId.Value
        );

        return Result.Success();
    }
}
