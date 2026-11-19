using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for <see cref="GetSwitchableTenantsQuery"/> enforcing strict symmetry with
/// <c>TenantContextMiddleware</c>'s <c>tenants.drill_down</c> authorization path.
/// </summary>
public sealed class GetSwitchableTenantsQueryHandler
    : IRequestHandler<GetSwitchableTenantsQuery, Result<PagedResult<SwitchableTenantResponse>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ITenantHierarchyService _tenantHierarchy;
    private readonly IOperationalScopeGrantRepository _operationalScopeGrants;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IScopeGrantResolver? _scopeGrantResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSwitchableTenantsQueryHandler"/> class.
    /// </summary>
    public GetSwitchableTenantsQueryHandler(
        ITenantRepository tenantRepository,
        ITenantHierarchyService tenantHierarchy,
        IOperationalScopeGrantRepository operationalScopeGrants,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IScopeGrantResolver? scopeGrantResolver = null
    )
    {
        _tenantRepository = tenantRepository;
        _tenantHierarchy = tenantHierarchy;
        _operationalScopeGrants = operationalScopeGrants;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _scopeGrantResolver = scopeGrantResolver;
    }

    /// <summary>
    /// Handles <see cref="GetSwitchableTenantsQuery"/> and returns authorized switchable tenants.
    /// </summary>
    public async Task<Result<PagedResult<SwitchableTenantResponse>>> Handle(
        GetSwitchableTenantsQuery request,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("tenants.drill_down")
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(
            request.PageSize,
            1,
            PagedResult<SwitchableTenantResponse>.MaxPageSize
        );

        var (authorized, accessibleTenantIds) = await ResolveAccessibleTenantIdsAsync(ct);
        if (!authorized)
        {
            return PagedResult<SwitchableTenantResponse>.Empty(page, pageSize);
        }

        var (items, totalCount) = await _tenantRepository.GetSwitchablePagedAsync(
            page,
            pageSize,
            request.Search,
            accessibleTenantIds,
            ct
        );

        var dtos = items
            .Select(t => new SwitchableTenantResponse(
                Id: _idEncryption.Encrypt(t.Id),
                Name: t.Name,
                Code: t.Code,
                Slug: t.Code,
                Status: t.IsSuspended
                    ? (string.IsNullOrWhiteSpace(t.SuspensionType) ? "Suspended" : t.SuspensionType)
                    : (t.IsActive ? "Active" : "Inactive"),
                HierarchyLevel: t.HierarchyLevel,
                ParentId: t.ParentTenantId.HasValue
                    ? _idEncryption.Encrypt(t.ParentTenantId.Value)
                    : null,
                IsActive: t.IsActive,
                IsSuspended: t.IsSuspended
            ))
            .ToList();

        return new PagedResult<SwitchableTenantResponse>(dtos, totalCount, page, pageSize);
    }

    private async Task<(
        bool Authorized,
        IReadOnlyList<Guid>? TenantIds
    )> ResolveAccessibleTenantIdsAsync(CancellationToken ct)
    {
        var claimTenantId = _currentUser.ClaimTenantId;
        if (claimTenantId.HasValue)
        {
            var ids = new List<Guid> { claimTenantId.Value };
            var descendants = await _tenantHierarchy.GetDescendantIdsAsync(claimTenantId.Value, ct);
            foreach (var descendantId in descendants)
            {
                if (descendantId != claimTenantId.Value)
                {
                    ids.Add(descendantId);
                }
            }

            return (true, ids);
        }

        if (!_currentUser.Id.HasValue || _currentUser.Id.Value == Guid.Empty)
        {
            return (false, null);
        }

        var adminId = _currentUser.Id.Value;

        if (_currentUser.IsSystemProtectedAdmin)
        {
            var grantedIds = await _operationalScopeGrants.GetActiveTenantContextTargetIdsAsync(
                adminId,
                ct
            );
            return grantedIds.Count > 0 ? (true, grantedIds) : (false, null);
        }

        if (_scopeGrantResolver is not null)
        {
            var scopeGrant = await _scopeGrantResolver.GetActiveGrantAsync(
                adminId,
                "tenants.drill_down",
                ct
            );
            if (
                scopeGrant is not null
                && scopeGrant.Scope.Trim().ToLowerInvariant()
                    is "all"
                        or "global"
                        or DataScope.AllTenants
            )
            {
                return (true, null);
            }
        }

        var targetIds = await _operationalScopeGrants.GetActiveTenantContextTargetIdsAsync(
            adminId,
            ct
        );
        return targetIds.Count > 0 ? (true, targetIds) : (false, null);
    }
}
