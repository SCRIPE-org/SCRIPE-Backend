using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// GET MY TENANT GROUPS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes read operations to resolve the <see cref="GetCurrentTenantUserGroupsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCurrentTenantUserGroupsQueryHandler
    : IRequestHandler<GetCurrentTenantUserGroupsQuery, Result<PagedResult<UserGroupListItemResponse>>>
{
    private readonly IUserGroupRepository _repo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetCurrentTenantUserGroupsQueryHandler(
        IUserGroupRepository repo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<PagedResult<UserGroupListItemResponse>>> Handle(
        GetCurrentTenantUserGroupsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        if (!_currentUser.HasPermissionForTenant("user_groups.view", tenantId))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Strict filtering: only return groups for this tenant, or system groups when the
        // shared target-permission check authorizes the protected platform admin.
        var result = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            request.IsActive,
            null,
            true,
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
