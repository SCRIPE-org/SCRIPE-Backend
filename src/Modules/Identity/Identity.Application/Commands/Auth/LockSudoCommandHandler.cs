using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="LockSudoCommand"/> by revoking the session-bound Sudo ticket in distributed cache.
/// </summary>
public sealed class LockSudoCommandHandler
    : IRequestHandler<LockSudoCommand, Result<SudoLockResponseDto>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="LockSudoCommandHandler"/> class.
    /// </summary>
    public LockSudoCommandHandler(ISudoService sudoService, ICurrentUser currentUser)
    {
        _sudoService = sudoService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Immediately steps down the caller's Sudo elevation.
    /// </summary>
    public async Task<Result<SudoLockResponseDto>> Handle(
        LockSudoCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsAdmin || _currentUser.Id is not Guid adminId || adminId == Guid.Empty)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                "Administrator authentication is required."
            );
        }

        return await _sudoService.LockAsync(adminId, cancellationToken);
    }
}
