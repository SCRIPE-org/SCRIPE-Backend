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
//  ROTATE SECRET
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the RotateWebhookSecretCommandHandler type.
/// </summary>
public sealed class RotateWebhookSecretCommandHandler
    : IRequestHandler<RotateWebhookSecretCommand, Result<WebhookSubscriptionResponse>>
{
    private readonly IWebhookRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IWebhookSecretProtector? _secretProtector;
    private readonly ILogger<RotateWebhookSecretCommandHandler> _logger;

    public RotateWebhookSecretCommandHandler(
        IWebhookRepository repo,
        IUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ILogger<RotateWebhookSecretCommandHandler> logger,
        IWebhookSecretProtector? secretProtector = null
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _logger = logger;
        _secretProtector = secretProtector;
    }

    public async Task<Result<WebhookSubscriptionResponse>> Handle(
        RotateWebhookSecretCommand request,
        CancellationToken cancellationToken
    )
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null)
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.Validation("Webhook.InvalidId", "Invalid webhook ID.")
            );

        var sub = await _repo.GetByIdAsync(id.Value, cancellationToken);
        if (
            sub is null
            || !CreateWebhookSubscriptionCommandHandler.HasTenantAccess(_currentUser, sub)
        )
            return Result.Failure<WebhookSubscriptionResponse>(
                Error.NotFound("Webhook.NotFound", _l.NotFound("webhook"))
            );

        // Move current secret to previous (24h grace period)
        sub.PreviousSecret = sub.Secret;
        sub.PreviousSecretExpiresAt = DateTime.UtcNow.AddHours(24);

        // Generate new 64-char hex secret (32 raw bytes); protect at rest before persistence.
        var newSecretBytes = RandomNumberGenerator.GetBytes(32);
        var newPlaintextSecret = Convert.ToHexStringLower(newSecretBytes);
        sub.Secret =
            _secretProtector is not null
                ? _secretProtector.Protect(newPlaintextSecret, sub.TenantId)
                : newPlaintextSecret;

        await _repo.UpdateAsync(sub, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Webhook {Id} secret rotated. Old secret valid until {ExpiresAt}",
            sub.Id,
            sub.PreviousSecretExpiresAt
        );

        // Return with ONE-TIME plaintext secret visible from in-memory generation.
        return Result.Success(
            CreateWebhookSubscriptionCommandHandler.MapToResponseWithSecret(
                sub,
                _idEncryption,
                newPlaintextSecret
            )
        );
    }
}
