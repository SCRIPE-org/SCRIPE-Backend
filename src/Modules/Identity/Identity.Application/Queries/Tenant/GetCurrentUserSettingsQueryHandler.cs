using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

// ═══════════════════════════════════════════════════════════
// USER PREFERENCES (GET / UPDATE) — per-user settings
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetCurrentUserSettingsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCurrentUserSettingsQueryHandler
    : IRequestHandler<GetCurrentUserSettingsQuery, Result<UserSettingsResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentUserSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentUserSettingsQueryHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentUserSettingsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<UserSettingsResponse>> Handle(
        GetCurrentUserSettingsQuery request,
        CancellationToken ct
    )
    {
        var user = await _userRepository.GetByIdIgnoreFiltersAsync(_currentUser.Id!.Value, ct);
        if (user == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        return new UserSettingsResponse
        {
            UserSettingsJson = user.UserSettingsJson,
            RowVersion = user.RowVersion,
        };
    }
}
