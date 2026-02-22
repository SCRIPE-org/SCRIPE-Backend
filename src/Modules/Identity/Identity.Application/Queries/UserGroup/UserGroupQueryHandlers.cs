using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;

// ═══════════════════════════════════════════════════════════════
// GET PAGINATED LIST (all tenants - super admin)
// ═══════════════════════════════════════════════════════════════

public sealed class GetUserGroupsQueryHandler
    : IQueryHandler<GetUserGroupsQuery, PagedResult<UserGroupListItemResponse>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;

    public GetUserGroupsQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<PagedResult<UserGroupListItemResponse>>> Handle(
        GetUserGroupsQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
            if (tenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID");
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "user_groups.view",
            ct
        );

        var result = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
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

// ═══════════════════════════════════════════════════════════════
// GET MY TENANT GROUPS
// ═══════════════════════════════════════════════════════════════

public sealed class GetMyTenantUserGroupsQueryHandler
    : IQueryHandler<GetMyTenantUserGroupsQuery, PagedResult<UserGroupListItemResponse>>
{
    private readonly IUserGroupRepository _repo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetMyTenantUserGroupsQueryHandler(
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
        GetMyTenantUserGroupsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        // Strict filtering: only return groups for this exact tenant (or null for super admins)
        var result = await _repo.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            request.IsActive,
            null,
            ct,
            strictTenantFilter: true // STRICT: exactly match tenantId including null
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

// ═══════════════════════════════════════════════════════════════
// GET BY ID (with full details)
// ═══════════════════════════════════════════════════════════════

public sealed class GetUserGroupByIdQueryHandler
    : IQueryHandler<GetUserGroupByIdQuery, UserGroupDetailResponse>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetUserGroupByIdQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<UserGroupDetailResponse>> Handle(
        GetUserGroupByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdWithDetailsAsync(id, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        var members =
            group
                .AdminUserGroups?.Where(aug => aug.Admin != null && !aug.IsDeleted)
                .Select(aug => new UserGroupMemberResponse(
                    _idEncryption.Encrypt(aug.AdminId),
                    aug.Admin!.FirstName,
                    aug.Admin!.LastName,
                    aug.Admin!.Username,
                    aug.Admin!.Email,
                    aug.Admin!.IsActive
                ))
                .ToList() ?? [];

        var roles =
            group
                .UserGroupRoles?.Where(ugr => ugr.Role != null && !ugr.IsDeleted)
                .Select(ugr => new UserGroupRoleResponse(
                    _idEncryption.Encrypt(ugr.RoleId),
                    ugr.Role!.NameEn,
                    ugr.Role!.NameAr,
                    ugr.Role!.Code,
                    ugr.Role!.RolePermissions?.Count ?? 0
                ))
                .ToList() ?? [];

        var restrictions =
            group
                .UserGroupRestrictions?.Where(r => !r.IsDeleted)
                .Select(r => new UserGroupRestrictionResponse(
                    r.PermissionCode,
                    string.IsNullOrEmpty(r.RestrictedFieldsJson)
                        ? []
                        : System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                            r.RestrictedFieldsJson
                        )
                        ?? []
                ))
                .ToList() ?? [];

        return new UserGroupDetailResponse(
            _idEncryption.Encrypt(group.Id),
            group.NameEn,
            group.NameAr,
            group.Code,
            group.DescriptionEn,
            group.DescriptionAr,
            group.TenantId.HasValue ? _idEncryption.Encrypt(group.TenantId.Value) : null,
            group.Tenant?.Name,
            group.IsActive,
            group.CreatedAt,
            group.ModifiedAt,
            members,
            roles,
            restrictions
        );
    }
}

// ═══════════════════════════════════════════════════════════════
// GET BY TENANT ID (lightweight, for tenant detail tab)
// ═══════════════════════════════════════════════════════════════

public sealed class GetUserGroupsByTenantQueryHandler
    : IQueryHandler<GetUserGroupsByTenantQuery, IReadOnlyList<UserGroupListItemResponse>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetUserGroupsByTenantQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<UserGroupListItemResponse>>> Handle(
        GetUserGroupsByTenantQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );

        var groups = await _repo.GetByTenantIdAsync(tenantId, ct);

        IReadOnlyList<UserGroupListItemResponse> dtos = groups
            .Select(g => new UserGroupListItemResponse(
                _idEncryption.Encrypt(g.Id),
                g.NameEn,
                g.NameAr,
                g.Code,
                g.DescriptionEn,
                g.DescriptionAr,
                g.TenantId.HasValue ? _idEncryption.Encrypt(g.TenantId.Value) : null,
                null,
                g.IsActive,
                g.AdminUserGroups?.Count ?? 0,
                g.UserGroupRoles?.Count ?? 0,
                g.CreatedAt
            ))
            .ToList();

        return Result.Success(dtos);
    }
}
