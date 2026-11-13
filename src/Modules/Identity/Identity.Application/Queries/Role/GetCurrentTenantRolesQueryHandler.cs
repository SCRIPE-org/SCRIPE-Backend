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
        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId, // Pass exact tenant ID (null for super admins)
            request.Search,
            null, // No accessibleTenantIds - strict match only
            true,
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
