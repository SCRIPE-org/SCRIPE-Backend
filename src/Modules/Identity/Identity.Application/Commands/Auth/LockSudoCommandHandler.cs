using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="LockSudoCommand"/> by revoking the session-bound Sudo ticket in distributed cache.
/// </summary>
public sealed class LockSudoCommandHandler
    : IRequestHandler<LockSudoCommand, Result<SudoLockResponseDto>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="LockSudoCommandHandler"/> class.
    /// </summary>
    public LockSudoCommandHandler(
        ISudoService sudoService,
        ICurrentUser currentUser,
        ILocalizer? localizer = null
    )
    {
        _sudoService = sudoService;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Immediately steps down the caller's Sudo elevation.
    /// </summary>
    public async Task<Result<SudoLockResponseDto>> Handle(
        LockSudoCommand request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsOperationalUser || _currentUser.Id is not Guid userId || userId == Guid.Empty)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                IdentityLocalizationFallback.Get(
                    _l,
                    "sudo.userAuthRequired",
                    "Operator authentication is required."
                )
            );
        }

        return await _sudoService.LockAsync(userId, cancellationToken);
    }
}
