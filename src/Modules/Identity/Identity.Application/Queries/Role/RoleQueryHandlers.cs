using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRolesQuery
/// </summary>
public sealed class GetRolesQueryHandler : IQueryHandler<GetRolesQuery, PagedResult<RoleResponse>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetRolesQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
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

        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,
            request.Search,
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

    public GetRoleByIdQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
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

        return new RoleResponse(
            Id: _idEncryption.Encrypt(role.Id),
            Name: role.Name,
            Code: role.Code,
            Description: role.Description,
            TenantId: role.TenantId.HasValue ? _idEncryption.Encrypt(role.TenantId.Value) : null,
            TenantName: role.Tenant?.Name,
            IsSystem: role.IsSystem,
            Priority: role.Priority,
            IsActive: role.IsActive,
            CreatedAt: role.CreatedAt,
            Permissions: role.RolePermissions.Select(rp => new RolePermissionResponse(
                    PermissionId: _idEncryption.Encrypt(rp.PermissionId),
                    PermissionCode: $"{rp.Permission.Resource}.{rp.Permission.Action}",
                    Description: rp.Permission.Description,
                    Scope: rp.ScopeOverride ?? rp.Permission.DefaultScope,
                    RestrictedFields: rp.RestrictedFieldsJson?.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries
                    ) ?? []
                ))
                .ToList()
        );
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

    public GetRolePermissionsQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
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

        return role
            .RolePermissions.Select(rp => new RolePermissionResponse(
                PermissionId: _idEncryption.Encrypt(rp.PermissionId),
                PermissionCode: $"{rp.Permission.Resource}.{rp.Permission.Action}",
                Description: rp.Permission.Description,
                Scope: rp.ScopeOverride ?? rp.Permission.DefaultScope,
                RestrictedFields: rp.RestrictedFieldsJson?.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries
                ) ?? []
            ))
            .ToList();
    }
}
