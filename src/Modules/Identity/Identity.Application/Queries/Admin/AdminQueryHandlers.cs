using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentAdminQuery
/// </summary>
public sealed class GetCurrentAdminQueryHandler : IQueryHandler<GetCurrentAdminQuery, AdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetCurrentAdminQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<AdminResponse>> Handle(
        GetCurrentAdminQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id == null)
        {
            return Error.Unauthorized("Not authenticated");
        }

        var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        return new AdminResponse(
            Id: _idEncryption.Encrypt(admin.Id),
            Username: admin.Username,
            FirstName: admin.FirstName,
            LastName: admin.LastName,
            Email: admin.Email,
            PhoneNumber: admin.PhoneNumber,
            IsActive: admin.IsActive,
            LastLoginAt: admin.LastLoginAt,
            CreatedAt: admin.CreatedAt,
            ModifiedAt: admin.ModifiedAt,
            Notes: admin.Notes,
            Roles: admin
                .AdminRoles.Where(ar => !ar.IsDeleted)
                .Select(ar => new AdminRoleResponse(
                    RoleId: _idEncryption.Encrypt(ar.RoleId),
                    RoleName: ar.Role.Name,
                    RoleCode: ar.Role.Code,
                    TenantId: ar.TenantId.HasValue
                        ? _idEncryption.Encrypt(ar.TenantId.Value)
                        : null,
                    TenantName: ar.Tenant?.Name,
                    InheritToChildren: ar.InheritToChildren,
                    ExpiresAt: ar.ExpiresAt
                ))
                .ToList()
        );
    }
}

/// <summary>
/// Handler for GetAdminRolesQuery
/// </summary>
public sealed class GetAdminRolesQueryHandler
    : IQueryHandler<GetAdminRolesQuery, List<AdminRoleResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetAdminRolesQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<AdminRoleResponse>>> Handle(
        GetAdminRolesQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.AdminId);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid admin ID");
        }

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        return admin
            .AdminRoles.Where(ar => !ar.IsDeleted)
            .Select(ar => new AdminRoleResponse(
                RoleId: _idEncryption.Encrypt(ar.RoleId),
                RoleName: ar.Role.Name,
                RoleCode: ar.Role.Code,
                TenantId: ar.TenantId.HasValue ? _idEncryption.Encrypt(ar.TenantId.Value) : null,
                TenantName: ar.Tenant?.Name,
                InheritToChildren: ar.InheritToChildren,
                ExpiresAt: ar.ExpiresAt
            ))
            .ToList();
    }
}
