using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="BeginSudoPasskeyCommand"/> by issuing an admin-bound <c>"sudo"</c> WebAuthn challenge.
/// </summary>
public sealed class BeginSudoPasskeyCommandHandler
    : IRequestHandler<BeginSudoPasskeyCommand, Result<PasskeyAuthenticationOptions>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeginSudoPasskeyCommandHandler"/> class.
    /// </summary>
    public BeginSudoPasskeyCommandHandler(ISudoService sudoService, ICurrentUser currentUser)
    {
        _sudoService = sudoService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Creates an authenticated <c>"sudo"</c> passkey assertion challenge for the current admin.
    /// </summary>
    public async Task<Result<PasskeyAuthenticationOptions>> Handle(
        BeginSudoPasskeyCommand request,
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

        return await _sudoService.BeginPasskeyChallengeAsync(adminId, cancellationToken);
    }
}
