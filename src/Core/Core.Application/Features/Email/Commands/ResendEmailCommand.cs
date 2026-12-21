using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Resend a previously sent or failed email — creates a new SentEmailLog entry
/// linked to the original, increments retry count across the root chain, and queues for sending.
/// </summary>
public sealed record ResendEmailCommand(string OriginalEmailId)
    : ICommand<string>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.ManualEmails.Enabled";
}

/// <summary>
/// Re-queues a tenant-scoped non-token email on <c>CommunicationDbContext</c>.
/// </summary>
public sealed class ResendEmailCommandHandler : IRequestHandler<ResendEmailCommand, Result<string>>
{
    private const int MaxRetries = 10;

    private readonly ISentEmailLogRepository _logRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILogger<ResendEmailCommandHandler> _logger;

    public ResendEmailCommandHandler(
        ISentEmailLogRepository logRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ILogger<ResendEmailCommandHandler> logger
    )
    {
        _logRepo = logRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        ResendEmailCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden("Must be authenticated to resend emails.");

        var decryptedId = _idEncryption.TryDecrypt(request.OriginalEmailId);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var original = await _logRepo.GetByIdAsync(decryptedId.Value, cancellationToken);
        if (original is null)
            return Error.NotFound("Original email not found.");

        // Defense-in-depth tenant ownership check
        if (_currentUser.TenantId.HasValue)
        {
            if (original.TenantId != _currentUser.TenantId)
                return Error.NotFound("Original email not found.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound("Original email not found.");
        }

        if (!Enum.IsDefined(original.RecipientType))
            return Error.Validation("Cannot resend an email with an unknown recipient type.");

        // Single-use token and auth emails must never be resent from history
        if (
            original.SenderRole == EmailSenderRole.Auth
            || EmailSecurityPolicies.IsOneTimeTokenTemplate(original.TemplateKey)
        )
        {
            return Error.Validation(
                "One-time token and authentication emails cannot be resent. Request a fresh token instead."
            );
        }

        // Enforce daily manual-email quota for tenant-scoped resends
        var quotaTenantId = original.TenantId ?? _currentUser.TenantId;
        if (quotaTenantId.HasValue)
        {
            var maxEmailsPerDay = await _featureChecker.GetLimitAsync(
                quotaTenantId.Value,
                "Communication.ManualEmails.MaxPerDay",
                cancellationToken
            );
            if (maxEmailsPerDay >= 0)
            {
                var startOfDay = DateTime.UtcNow.Date;
                var sentTodayCount = await _logRepo.CountAsync(
                    x =>
                        x.TenantId == quotaTenantId.Value
                        && x.CreatedAt >= startOfDay
                        && !x.IsDeleted,
                    cancellationToken
                );
                if (sentTodayCount >= maxEmailsPerDay)
                {
                    return Error.Validation(
                        $"Maximum manual emails limit reached for today ({maxEmailsPerDay})."
                    );
                }
            }
        }

        // Enforce root-chain retry cap so resending the root record repeatedly cannot bypass MaxRetries
        var rootEmailId = original.OriginalEmailId ?? original.Id;
        var priorChainResends = await _logRepo.CountAsync(
            x => x.OriginalEmailId == rootEmailId && !x.IsDeleted,
            cancellationToken
        );
        var effectiveRetryCount = Math.Max(original.RetryCount, priorChainResends);
        if (effectiveRetryCount >= MaxRetries)
        {
            return Error.Validation($"Maximum retry limit ({MaxRetries}) reached for this email.");
        }

        var newEntry = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            TenantId = original.TenantId,
            To = original.To,
            Subject = original.Subject,
            Body = original.Body,
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = DateTime.UtcNow,
            SentByAdminId = _currentUser.Id.Value,
            TemplateKey = original.TemplateKey,
            RecipientType = original.RecipientType,
            RecipientId = original.RecipientId,
            Cc = original.Cc,
            Bcc = original.Bcc,
            Attachments = original.Attachments,
            SenderRole = original.SenderRole,
            RetryCount = effectiveRetryCount + 1,
            OriginalEmailId = rootEmailId,
        };

        await _logRepo.AddAsync(newEntry, cancellationToken);
        await _logRepo.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Email resent: NewId={NewId}, RootEmailId={RootEmailId}, RetryCount={RetryCount}, SentBy={AdminId}",
            newEntry.Id,
            rootEmailId,
            newEntry.RetryCount,
            _currentUser.Id
        );

        return _idEncryption.Encrypt(newEntry.Id);
    }
}
