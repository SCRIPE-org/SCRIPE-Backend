using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

// ═══════════════════════════════════════════════════════════
// GET SETTINGS AUDIT LOG (version history)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetSettingsAuditLogQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetSettingsAuditLogQueryHandler
    : IRequestHandler<GetSettingsAuditLogQuery, Result<PagedResult<SettingsAuditLogEntry>>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSettingsAuditLogQueryHandler"/>.
    /// </summary>
    /// <param name="customizationRepo">Repository for querying tenant and system customization settings.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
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

    /// <summary>
    /// Handles <see cref="GetSettingsAuditLogQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<SettingsAuditLogEntry>>> Handle(
        GetSettingsAuditLogQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId; // null for system admin
        if (
            !tenantId.HasValue
            && (
                _currentUser.ContextTenantId.HasValue
                || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.view")
            )
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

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
