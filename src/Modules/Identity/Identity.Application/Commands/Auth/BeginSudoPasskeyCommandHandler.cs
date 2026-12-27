using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="BeginSudoPasskeyCommand"/> by issuing a user-bound <c>"sudo"</c> WebAuthn challenge.
/// </summary>
public sealed class BeginSudoPasskeyCommandHandler
    : IRequestHandler<BeginSudoPasskeyCommand, Result<PasskeyAuthenticationOptions>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="BeginSudoPasskeyCommandHandler"/> class.
    /// </summary>
    public BeginSudoPasskeyCommandHandler(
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
    /// Creates an authenticated <c>"sudo"</c> passkey assertion challenge for the current user.
    /// </summary>
    public async Task<Result<PasskeyAuthenticationOptions>> Handle(
        BeginSudoPasskeyCommand request,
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

        return await _sudoService.BeginPasskeyChallengeAsync(userId, cancellationToken);
    }
}
