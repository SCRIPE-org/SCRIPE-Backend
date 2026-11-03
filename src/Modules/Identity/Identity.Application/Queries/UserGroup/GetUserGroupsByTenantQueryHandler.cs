using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;


// ═══════════════════════════════════════════════════════════════
// GET BY TENANT ID (lightweight, for tenant detail tab)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetUserGroupsByTenant"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetUserGroupsByTenantQueryHandler
    : IRequestHandler<GetUserGroupsByTenantQuery, Result<IReadOnlyList<UserGroupListItemResponse>>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetUserGroupsByTenantQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<UserGroupListItemResponse>>> Handle(
        GetUserGroupsByTenantQuery request,
        CancellationToken ct
    )
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        var tenantId = tenantIdDecrypted.Value;

        // A null accessible-tenant list represents an unrestricted data scope, but that
        // scope alone does not authorize a tenantless platform admin to enter tenant data.
        // Match the tenant detail tabs: require both the feature permission and an explicit
        // tenant-access decision before calling a repository that bypasses global filters.
        if (
            !_currentUser.HasPermission("user_groups.view")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "user_groups.view",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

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
