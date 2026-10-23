using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


// ═══════════════════════════════════════════════════════════
// ADMIN PREFERENCES (GET / UPDATE) — per-admin settings
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetMyAdminSettings"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetMyAdminSettingsQueryHandler
    : IRequestHandler<GetMyAdminSettingsQuery, Result<AdminSettingsResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetMyAdminSettingsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<AdminSettingsResponse>> Handle(
        GetMyAdminSettingsQuery request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        return new AdminSettingsResponse
        {
            AdminSettingsJson = admin.AdminSettingsJson,
        };
    }
}
