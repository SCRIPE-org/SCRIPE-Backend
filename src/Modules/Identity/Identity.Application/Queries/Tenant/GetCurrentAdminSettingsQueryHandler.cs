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
// ADMIN PREFERENCES (GET / UPDATE) — per-admin settings
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetCurrentAdminSettingsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCurrentAdminSettingsQueryHandler
    : IRequestHandler<GetCurrentAdminSettingsQuery, Result<AdminSettingsResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentAdminSettingsQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentAdminSettingsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentAdminSettingsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<AdminSettingsResponse>> Handle(
        GetCurrentAdminSettingsQuery request,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        return new AdminSettingsResponse
        {
            AdminSettingsJson = admin.AdminSettingsJson,
            RowVersion = admin.RowVersion,
        };
    }
}
