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
// GET SETTINGS AUDIT LOG (version history)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class GetSettingsAuditLogQueryHandler
    : IQueryHandler<GetSettingsAuditLogQuery, PagedResult<SettingsAuditLogEntry>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetSettingsAuditLogQueryHandler(
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customizationRepo = customizationRepo;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<PagedResult<SettingsAuditLogEntry>>> Handle(
        GetSettingsAuditLogQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId; // null for system admin

        var (items, totalCount) = await _customizationRepo.GetAuditLogPagedAsync(
            tenantId, request.Page, request.PageSize, ct);

        var entries = items.Select(x => new SettingsAuditLogEntry
        {
            VersionNumber = x.VersionNumber,
            ChangeType = x.ChangeType,
            ChangedByAdminName = x.ChangedByAdmin?.Username,
            ChangedAt = x.ChangedAt,
        }).ToList();

        return new PagedResult<SettingsAuditLogEntry>(entries, totalCount, request.Page, request.PageSize);
    }
}
