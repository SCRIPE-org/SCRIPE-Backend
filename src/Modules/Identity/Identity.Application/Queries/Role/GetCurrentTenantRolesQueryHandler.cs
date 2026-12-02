using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetCurrentTenantRolesQuery - strict tenant filtering
/// - If TenantId == null (super admin): returns roles where TenantId == null
/// - Else: returns roles where TenantId == currentUser.TenantId
/// </summary>
public sealed class GetCurrentTenantRolesQueryHandler
    : IRequestHandler<GetCurrentTenantRolesQuery, Result<PagedResult<RoleListItemResponse>>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantRolesQueryHandler"/>.
    /// </summary>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCurrentTenantRolesQueryHandler(
        IRoleRepository roleRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantRolesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<RoleListItemResponse>>> Handle(
        GetCurrentTenantRolesQuery request,
        CancellationToken ct
    )
    {
        // Get current user's tenant ID from token
        var tenantId = _currentUser.TenantId;

        if (!_currentUser.HasPermissionForTenant("roles.view", tenantId))
            return Error.NotFound(ErrorCodes.NotFound, "Roles not found");

        // Strict filtering: only return roles for this exact tenant (or null for super admins)
        // strictTenantFilter = true ensures TenantId == null matching works
        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _roleRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    tenantId, // Pass exact tenant ID (null for super admins)
                    request.Search,
                    null, // No accessibleTenantIds - strict match only
                    true,
                    ct
                )
                : await _roleRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    tenantId, // Pass exact tenant ID (null for super admins)
                    request.Search,
                    null, // No accessibleTenantIds - strict match only
                    true,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = _mapper.Map<List<RoleListItemResponse>>(items);
        return new PagedResult<RoleListItemResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
