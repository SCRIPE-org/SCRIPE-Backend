using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// GET PAGINATED LIST (system and accessible tenant scopes)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes read operations to resolve the <see cref="GetUserGroups"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetUserGroupsQueryHandler
    : IRequestHandler<GetUserGroupsQuery, Result<PagedResult<UserGroupListItemResponse>>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public GetUserGroupsQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<UserGroupListItemResponse>>> Handle(
        GetUserGroupsQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID");
        }

        if (!_currentUser.HasPermission("user_groups.view"))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "You do not have permission to view user groups."
            );
        }

        // A null accessible-tenant list may mean unrestricted scope for a platform
        // principal; it does not authorize a specific tenant target by itself.
        if (tenantId.HasValue && !_currentUser.CanAccessTenant(tenantId.Value))
        {
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "user_groups.view",
            ct
        );

        if (
            tenantId.HasValue
            && accessibleTenantIds != null
            && !accessibleTenantIds.Contains(tenantId.Value)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");
        }

        // With no tenant filter and an unrestricted scope, the repository returns
        // platform-owned groups (TenantId == null). Only the system-protected admin
        // may access those system-level resources.
        if (
            !tenantId.HasValue
            && accessibleTenantIds is null
            && !_currentUser.CanAccessTenant(null)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "User groups not found");
        }

        var result = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            false,
            ct
        );

        var dtos = result
            .Items.Select(g => new UserGroupListItemResponse(
                _idEncryption.Encrypt(g.Id),
                g.NameEn,
                g.NameAr,
                g.Code,
                g.DescriptionEn,
                g.DescriptionAr,
                g.TenantId.HasValue ? _idEncryption.Encrypt(g.TenantId.Value) : null,
                g.Tenant?.Name,
                g.IsActive,
                g.AdminUserGroups?.Count ?? 0,
                g.UserGroupRoles?.Count ?? 0,
                g.CreatedAt
            ))
            .ToList();

        return new PagedResult<UserGroupListItemResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}
