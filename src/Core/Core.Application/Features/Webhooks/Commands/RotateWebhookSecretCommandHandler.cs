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
    private readonly IWebhookUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IWebhookSecretProtector _secretProtector;
    private readonly ILogger<RotateWebhookSecretCommandHandler> _logger;

    public RotateWebhookSecretCommandHandler(
        IWebhookRepository repo,
        IWebhookUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IWebhookSecretProtector secretProtector,
        ILogger<RotateWebhookSecretCommandHandler> logger
    )
    {
        _repo = repo;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _secretProtector =
            secretProtector ?? throw new ArgumentNullException(nameof(secretProtector));
        _logger = logger;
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

        // Generate new sc_whsec_ + 64-char hex secret (256-bit entropy); protect at rest before persistence (fail closed).
        var newSecretBytes = RandomNumberGenerator.GetBytes(32);
        var newPlaintextSecret =
            WebhookSubscriptionPolicy.SigningSecretPrefix
            + Convert.ToHexStringLower(newSecretBytes);
        sub.Secret = _secretProtector.Protect(newPlaintextSecret, sub.TenantId);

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
