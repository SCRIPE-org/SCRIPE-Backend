using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRolesQuery - with tenant access filtering
/// </summary>
public sealed class GetRolesQueryHandler : IQueryHandler<GetRolesQuery, PagedResult<RoleResponse>>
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

    public async Task<Result<PagedResult<RoleResponse>>> Handle(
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
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.view", ct);

        // For roles: include global roles (TenantId = null) + roles in accessible tenants
        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<RoleResponse>>(items);
        return new PagedResult<RoleResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

/// <summary>
/// Handler for GetRoleByIdQuery
/// </summary>
public sealed class GetRoleByIdQueryHandler : IQueryHandler<GetRoleByIdQuery, RoleResponse>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetRoleByIdQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<RoleResponse>> Handle(GetRoleByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid role ID");
        }

        var role = await _roleRepository.GetWithPermissionsAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        return _mapper.Map<RoleResponse>(role);
    }
}

/// <summary>
/// Handler for GetRolePermissionsQuery
/// </summary>
public sealed class GetRolePermissionsQueryHandler
    : IQueryHandler<GetRolePermissionsQuery, List<RolePermissionResponse>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetRolePermissionsQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<List<RolePermissionResponse>>> Handle(
        GetRolePermissionsQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.RoleId);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid role ID");
        }

        var role = await _roleRepository.GetWithPermissionsAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        return _mapper.Map<List<RolePermissionResponse>>(role.RolePermissions.ToList());
    }
}
