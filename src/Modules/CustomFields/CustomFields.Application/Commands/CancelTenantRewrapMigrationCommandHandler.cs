using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler to cancel a pending or in-progress rewrap migration session.
/// </summary>
public sealed class CancelTenantRewrapMigrationCommandHandler
    : IRequestHandler<CancelTenantRewrapMigrationCommand, Result<bool>>
{
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CancelTenantRewrapMigrationCommandHandler(
        IMigrationSessionRepository sessionRepo,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _sessionRepo = sessionRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(
        CancelTenantRewrapMigrationCommand request,
        CancellationToken ct
    )
    {
        var sessionId = _idEncryption.TryDecrypt(request.SessionId);
        if (sessionId is null || sessionId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["customFields.invalidSessionId", "Invalid session identifier."]
            );
        }

        var session = await _sessionRepo.GetByIdAsync(sessionId.Value, ct);
        if (session is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.sessionNotFound", "Migration session not found."]
            );
        }

        if (
            session.Status == MigrationSessionStatus.Completed
            || session.Status == MigrationSessionStatus.Cancelled
        )
        {
            return true;
        }

        session.Status = MigrationSessionStatus.Cancelled;
        session.CompletedAt = DateTime.UtcNow;

        _sessionRepo.Update(session);
        await _unitOfWork.SaveChangesAsync(ct);

        return true;
    }
}
