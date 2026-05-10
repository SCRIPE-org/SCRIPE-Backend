using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRolesQuery - with tenant access filtering
/// </summary>
public sealed class GetRolesQueryHandler
    : IQueryHandler<GetRolesQuery, PagedResult<RoleListItemResponse>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetRolesQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<RoleListItemResponse>>> Handle(
        GetRolesQuery request,
        CancellationToken ct
    )
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.Decrypt(request.TenantId);
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.view",
            ct
        );

        // For roles: include global roles (TenantId = null) + roles in accessible tenants
        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            accessibleTenantIds,
            request.Strict,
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
