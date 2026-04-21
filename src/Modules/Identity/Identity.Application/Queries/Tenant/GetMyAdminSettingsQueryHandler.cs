using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// ADMIN PREFERENCES (GET / UPDATE) â€” per-admin settings
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetMyAdminSettingsQueryHandler
    : IQueryHandler<GetMyAdminSettingsQuery, AdminSettingsResponse>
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
        var admin = await _adminRepository.GetByIdAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        return new AdminSettingsResponse
        {
            AdminSettingsJson = admin.AdminSettingsJson,
        };
    }
}
