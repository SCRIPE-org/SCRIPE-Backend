using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles <see cref="GetSudoStatusQuery"/> via the session-bound <see cref="ISudoService"/>.
/// </summary>
public sealed class GetSudoStatusQueryHandler
    : IRequestHandler<GetSudoStatusQuery, Result<SudoStatusDto>>
{
    private readonly ISudoService _sudoService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSudoStatusQueryHandler"/> class.
    /// </summary>
    public GetSudoStatusQueryHandler(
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
    /// Executes the Sudo status check for the authenticated administrator.
    /// </summary>
    public async Task<Result<SudoStatusDto>> Handle(
        GetSudoStatusQuery request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsAdmin || _currentUser.Id is not Guid adminId || adminId == Guid.Empty)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                IdentityLocalizationFallback.Get(
                    _l,
                    "sudo.adminAuthRequired",
                    "Administrator authentication is required."
                )
            );
        }

        return await _sudoService.GetStatusAsync(adminId, cancellationToken);
    }
}
