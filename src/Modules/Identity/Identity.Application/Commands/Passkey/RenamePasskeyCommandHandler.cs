using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Rename a passkey (update the friendly device name).
/// </summary>
public sealed class RenamePasskeyHandler : IRequestHandler<RenamePasskeyCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ILogger<RenamePasskeyHandler> _logger;

    public RenamePasskeyHandler(
        ICurrentUser currentUser,
        IAdminPasskeyRepository passkeyRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ILogger<RenamePasskeyHandler> logger
    )
    {
        _currentUser = currentUser;
        _passkeyRepository = passkeyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result> Handle(RenamePasskeyCommand request, CancellationToken ct)
    {
        var adminId = _currentUser.Id;
        if (!adminId.HasValue)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication required");

        var passkey = await _passkeyRepository.GetByIdAsync(request.PasskeyId, ct);
        if (passkey is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("passkey"));

        if (passkey.AdminId != adminId.Value)
            return Error.Forbidden(ErrorCodes.Forbidden, "You can only rename your own passkeys.");

        var oldName = passkey.DeviceName;
        passkey.DeviceName = request.NewName.Trim();
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Passkey {PasskeyId} renamed from '{OldName}' to '{NewName}' by admin {AdminId}",
            request.PasskeyId,
            oldName,
            request.NewName,
            adminId.Value
        );

        return Result.Success();
    }
}
