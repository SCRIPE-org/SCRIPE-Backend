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
    : IRequestHandler<
        GetCurrentTenantUserGroupsQuery,
        Result<PagedResult<UserGroupListItemResponse>>
    >
{
    private readonly IUserGroupRepository _repo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantUserGroupsQueryHandler"/>.
    /// </summary>
    /// <param name="repo">Repository for querying user group entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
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

    /// <summary>
    /// Handles <see cref="GetCurrentTenantUserGroupsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
                g.UserGroupMemberships?.Count ?? 0,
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
