using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Rename a registered passkey by encrypted ID, enforcing owner match and optimistic concurrency.
/// </summary>
public sealed class RenamePasskeyHandler : IRequestHandler<RenamePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<RenamePasskeyHandler> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RenamePasskeyHandler"/>.
    /// </summary>
    public RenamePasskeyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdEncryptionService idEncryptionService,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<RenamePasskeyHandler> logger
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _idEncryptionService = idEncryptionService;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    /// <summary>
    /// Updates the friendly device name of a passkey owned by the current administrator.
    /// </summary>
    public async Task<Result> Handle(RenamePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
        {
            return Error.Unauthorized(
                ErrorCodes.Unauthorized,
                IdentityLocalizationFallback.Get(
                    _l,
                    "auth.notAuthenticated",
                    "Authentication required"
                )
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                IdentityLocalizationFallback.Get(
                    _l,
                    "auth.impersonationWriteForbidden",
                    "Personal preferences and pinned workspaces cannot be modified while impersonating another administrator."
                )
            );
        }

        var passkeyId = _idEncryptionService.TryDecrypt(request.PasskeyId);
        if (!passkeyId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        var passkey = await _passkeyRepository.GetByIdAsync(passkeyId.Value, ct);
        if (passkey is null || passkey.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        if (passkey.AdminId != adminId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                IdentityLocalizationFallback.Get(
                    _l,
                    "passkey.renameOwnOnly",
                    "You can only rename your own passkeys."
                )
            );
        }

        if (
            request.RowVersion is { Length: > 0 }
            && passkey.RowVersion is { Length: > 0 }
            && !passkey.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The passkey record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        var oldName = passkey.DeviceName;
        passkey.DeviceName = request.NewName.Trim();
        passkey.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The passkey record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        _logger.LogInformation(
            "Passkey {PasskeyId} renamed from '{OldName}' to '{NewName}' by admin {AdminId}",
            passkey.Id,
            oldName,
            passkey.DeviceName,
            adminId.Value
        );

        return Result.Success();
    }
}
