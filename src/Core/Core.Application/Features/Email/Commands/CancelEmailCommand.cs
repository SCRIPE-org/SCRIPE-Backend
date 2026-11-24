using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Core.Application.Features.Email.Commands;

/// <summary>
/// Cancel a pending email — only emails with Pending status can be cancelled.
/// </summary>
public sealed record CancelEmailCommand(string EmailId) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Cancels a pending tenant-scoped email on <c>CommunicationDbContext</c>.
/// </summary>
public sealed class CancelEmailCommandHandler : IRequestHandler<CancelEmailCommand, Result<bool>>
{
    private readonly ISentEmailLogRepository _logRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<CancelEmailCommandHandler> _logger;

    public CancelEmailCommandHandler(
        ISentEmailLogRepository logRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILogger<CancelEmailCommandHandler> logger
    )
    {
        _logRepo = logRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _logger = logger;
    }

    public async Task<Result<bool>> Handle(
        CancelEmailCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
            return Error.Forbidden("Must be authenticated to cancel emails.");

        var decryptedId = _idEncryption.TryDecrypt(request.EmailId);
        if (decryptedId is null)
            return Error.Validation("Invalid email ID.");

        var log = await _logRepo.GetByIdAsync(decryptedId.Value, cancellationToken);
        if (log is null)
            return Error.NotFound("Email log not found.");

        // Defense-in-depth tenant ownership check
        if (_currentUser.TenantId.HasValue)
        {
            if (log.TenantId != _currentUser.TenantId)
                return Error.NotFound("Email log not found.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound("Email log not found.");
        }

        if (log.Status != EmailDeliveryStatus.Pending)
            return Error.Validation("Only pending emails can be cancelled.");

        log.Status = EmailDeliveryStatus.Cancelled;
        await _logRepo.UpdateAsync(log, cancellationToken);
        await _logRepo.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Pending email cancelled: Id={Id}, CancelledBy={AdminId}",
            log.Id,
            _currentUser.Id
        );

        return true;
    }
}
