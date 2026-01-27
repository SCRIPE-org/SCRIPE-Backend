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

    public GetRolesQueryHandler(IRoleRepository roleRepository, IIdEncryptionService idEncryption)
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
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

        var roles = await _roleRepository.GetAllAsync(ct);

        // Filter by tenant
        if (tenantId.HasValue)
        {
            roles = roles.Where(r => r.TenantId == tenantId).ToList();
        }

        // Filter by search
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLowerInvariant();
            roles = roles
                .Where(r =>
                    r.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || r.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (
                        r.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false
                    )
                )
                .ToList();
        }

        var totalCount = roles.Count();
        var items = roles
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new RoleResponse(
                Id: _idEncryption.Encrypt(r.Id),
                Name: r.Name,
                Code: r.Code,
                Description: r.Description,
                TenantId: r.TenantId.HasValue ? _idEncryption.Encrypt(r.TenantId.Value) : null,
                TenantName: r.Tenant?.Name,
                IsSystem: r.IsSystem,
                Priority: r.Priority,
                IsActive: r.IsActive,
                CreatedAt: r.CreatedAt,
                Permissions: r.RolePermissions.Select(rp => new RolePermissionResponse(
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
            ))
            .ToList();

        return new PagedResult<RoleResponse>(items, totalCount, request.Page, request.PageSize);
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
