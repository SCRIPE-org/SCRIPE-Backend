using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Get admin by ID query
/// </summary>
public sealed record GetAdminByIdQuery(string EncryptedId) : IQuery<AdminResponse>;

/// <summary>
/// Handler for get admin by ID query
/// </summary>
public sealed class GetAdminByIdQueryHandler : IQueryHandler<GetAdminByIdQuery, AdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetAdminByIdQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption)
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<AdminResponse>> Handle(GetAdminByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.EncryptedId);
        if (!id.HasValue)
        {
            return Error.NotFound("Admin not found");
        }

        var admin = await _adminRepository.GetWithRolesAsync(id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        var roles = admin.AdminRoles
            .Where(ar => ar.IsActive && !ar.IsDeleted)
            .Select(ar => new AdminRoleResponse(
                RoleId: _idEncryption.Encrypt(ar.RoleId),
                RoleName: ar.Role.Name,
                RoleCode: ar.Role.Code,
                SiteId: ar.SiteId.HasValue ? _idEncryption.Encrypt(ar.SiteId.Value) : null,
                SiteName: ar.Site?.Name,
                InheritToChildren: ar.InheritToChildren,
                ExpiresAt: ar.ExpiresAt
            )).ToList();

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
            Roles: roles
        );
    }
}
