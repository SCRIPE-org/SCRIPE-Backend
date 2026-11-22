using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Email.Commands;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Command
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Resend a previously sent or failed email — creates a new SentEmailLog entry
/// linked to the original, increments retry count, and queues for sending.
/// </summary>
public sealed record ResendEmailCommand(string OriginalEmailId)
    : ICommand<string>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Handler
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the ResendEmailCommandHandler type.
/// </summary>
public sealed class ResendEmailCommandHandler : IRequestHandler<ResendEmailCommand, Result<string>>
{
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<ResendEmailCommandHandler> _logger;

    public ResendEmailCommandHandler(
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<ResendEmailCommandHandler> logger
    )
    {
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        ResendEmailCommand request,
        CancellationToken cancellationToken
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.OriginalEmailId);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var original = await _logRepo.GetByIdAsync(decryptedId.Value, cancellationToken);

        if (original is null)
            return Error.NotFound("Original email not found.");

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden("Must be authenticated to resend emails.");

        // Enforce max retry limit
        const int maxRetries = 10;
        if (original.RetryCount >= maxRetries)
            return Error.Validation($"Maximum retry limit ({maxRetries}) reached for this email.");

        // Create a new log entry linked to the original
        var newEntry = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            TenantId = original.TenantId,
            To = original.To,
            Subject = original.Subject,
            Body = original.Body,
            Status = EmailDeliveryStatus.Pending,
            ScheduledAt = DateTime.UtcNow, // Send immediately
            SentByAdminId = _currentUser.Id.Value,
            TemplateKey = original.TemplateKey,
            RecipientType = original.RecipientType,
            RecipientId = original.RecipientId,
            Cc = original.Cc,
            Bcc = original.Bcc,
            RetryCount = original.RetryCount + 1,
            OriginalEmailId = original.OriginalEmailId ?? original.Id, // Link to root original
        };

        await _logRepo.AddAsync(newEntry, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Email resent: NewId={NewId}, OriginalId={OriginalId}, RetryCount={RetryCount}, SentBy={AdminId}",
            newEntry.Id,
            request.OriginalEmailId,
            newEntry.RetryCount,
            _currentUser.Id
        );

        return _idEncryption.Encrypt(newEntry.Id);
    }
}
