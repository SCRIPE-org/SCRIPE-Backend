using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// GET PAGINATED LIST (all tenants - super admin)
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
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID");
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
