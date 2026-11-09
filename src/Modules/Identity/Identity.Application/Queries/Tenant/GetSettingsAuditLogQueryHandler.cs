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
// GET SETTINGS AUDIT LOG (version history)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetSettingsAuditLog"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSettingsAuditLogQueryHandler
    : IRequestHandler<GetSettingsAuditLogQuery, Result<PagedResult<SettingsAuditLogEntry>>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetSettingsAuditLogQueryHandler(
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _customizationRepo = customizationRepo;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<PagedResult<SettingsAuditLogEntry>>> Handle(
        GetSettingsAuditLogQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId; // null for system admin

        var (items, totalCount) = await _customizationRepo.GetAuditLogPagedAsync(
            tenantId,
            request.Page,
            request.PageSize,
            ct
        );

        var entries = items
            .Select(x => new SettingsAuditLogEntry
            {
                VersionNumber = x.VersionNumber,
                ChangeType = x.ChangeType,
                ChangedByAdminName = x.ChangedByAdmin?.Username,
                ChangedAt = x.ChangedAt,
            })
            .ToList();

        return new PagedResult<SettingsAuditLogEntry>(
            entries,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
