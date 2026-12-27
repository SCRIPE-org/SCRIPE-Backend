using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="VerifySudoCommand"/> by delegating anti-downgrade factor verification
/// and cryptographic ticket issuance to <see cref="ISudoService"/>.
/// </summary>
public sealed class VerifySudoCommandHandler
    : IRequestHandler<VerifySudoCommand, Result<SudoVerifyResponseDto>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifySudoCommandHandler"/> class.
    /// </summary>
    public VerifySudoCommandHandler(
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
    /// Verifies the requested step-up factor and issues a session-bound X-Sudo-Token ticket.
    /// </summary>
    public async Task<Result<SudoVerifyResponseDto>> Handle(
        VerifySudoCommand command,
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

        return await _sudoService.VerifyAndIssueAsync(userId, command.Request, cancellationToken);
    }
}
