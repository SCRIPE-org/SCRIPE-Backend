using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Email.Commands;

// ═══════════════════════════════════════════════════════════
// Command
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Cancel a pending email — only emails with Pending status can be cancelled.
/// </summary>
public sealed record CancelEmailCommand(string EmailId) : ICommand<bool>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class CancelEmailCommandHandler : ICommandHandler<CancelEmailCommand, bool>
{
    private readonly ISentEmailLogRepository _logRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<CancelEmailCommandHandler> _logger;

    public CancelEmailCommandHandler(
        ISentEmailLogRepository logRepo,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<CancelEmailCommandHandler> logger
    )
    {
        _logRepo = logRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<bool>> Handle(CancelEmailCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.EmailId);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var log = await _logRepo.GetByIdAsync(decryptedId.Value, ct);

        if (log is null)
            return Error.NotFound("Email log not found.");

        if (log.Status != EmailDeliveryStatus.Pending)
            return Error.Validation("Only pending emails can be cancelled.");

        log.Status = EmailDeliveryStatus.Cancelled;
        await _logRepo.UpdateAsync(log, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Pending email cancelled: Id={Id}, To={To}, CancelledBy={AdminId}",
            request.EmailId,
            log.To,
            _currentUser.Id
        );

        return true;
    }
}
