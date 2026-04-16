using AutoMapper;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Admin entity mappings.
///
/// MAPPING STRATEGY:
/// - Entity → Response DTO: Used by Query Handlers (AutoMapper)
/// - Request DTO → Entity: NOT used (Command Handlers use manual mapping for business logic)
///
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class AdminMappingProfile : Profile
{
    public AdminMappingProfile()
    {
        // AdminRole -> AdminRoleResponse (must be defined first for nested mapping)
        CreateMap<AdminRole, AdminRoleResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new AdminRoleResponse(
                        ctx.Mapper.Map<string>(src.RoleId),
                        src.Role?.NameEn ?? string.Empty,
                        src.Role?.NameAr ?? string.Empty,
                        src.Role?.Code ?? string.Empty,
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.InheritToChildren,
                        src.ExpiresAt
                    )
            )
            .ForMember(d => d.RoleId, opt => opt.MapFrom<AdminRoleIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<AdminRoleTenantIdResolver>());

        // Admin -> AdminResponse (with roles and permissions)
        CreateMap<Admin, AdminResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new AdminResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Username,
                        src.FirstName,
                        src.LastName,
                        src.PhoneNumber,
                        src.Email,
                        src.ProfileImageUrl,
                        src.IsActive,
                        src.LastLoginAt,
                        src.CreatedAt,
                        src.ModifiedAt,
                        src.Notes,
                        ctx.Mapper.Map<IReadOnlyList<AdminRoleResponse>>(
                            src.AdminRoles.Where(ar => !ar.IsDeleted).ToList()
                        ),
                        // Calculate effective permissions: flatten all permissions from active roles
                        src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                            .SelectMany(ar => ar.Role?.RolePermissions ?? [])
                            .Where(rp => rp.Permission != null)
                            .Select(rp => rp.Permission.PermissionCode)
                            .Distinct()
                            .OrderBy(p => p)
                            .ToList(),
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.IsSuperAdmin,
                        src.IsProtected,
                        src.IsAccountActivated,
                        src.MustChangePassword,
                        src.IsTwoFactorEnabled,
                        // Count remaining backup codes from JSON
                        string.IsNullOrEmpty(src.BackupCodesJson)
                            ? null
                            : (int?)
                                System
                                    .Text.Json.JsonSerializer.Deserialize<List<string?>>(
                                        src.BackupCodesJson
                                    )
                                    ?.Count(c => c != null),
                        // Password expiry (90-day policy)
                        src.PasswordLastChanged.HasValue
                            && (DateTime.UtcNow - src.PasswordLastChanged.Value).TotalDays > 90,
                        src.PasswordLastChanged.HasValue
                            ? (int?)
                                Math.Max(
                                    0,
                                    90
                                        - (int)
                                            (
                                                DateTime.UtcNow - src.PasswordLastChanged.Value
                                            ).TotalDays
                                )
                            : null,
                        src.PasswordLastChanged
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<AdminIdResolver>());

        // Admin -> AdminListResponse
        CreateMap<Admin, AdminListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new AdminListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Username,
                        src.FirstName,
                        src.LastName,
                        src.PhoneNumber,
                        src.Email,
                        src.ProfileImageUrl,
                        src.IsActive,
                        src.LastLoginAt,
                        src.CreatedAt,
                        src.TenantId.HasValue ? ctx.Mapper.Map<string>(src.TenantId) : null,
                        src.Tenant?.Name,
                        src.IsSuperAdmin,
                        // Get role names from AdminRoles navigation property
                        src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                            .Select(ar => ar.Role!.NameEn)
                            .ToList(),
                        src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                            .Select(ar => ar.Role!.NameAr)
                            .ToList(),
                        // Get group names from AdminUserGroups navigation property
                        src.AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                            .Select(aug => aug.UserGroup!.NameEn)
                            .ToList(),
                        src.AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                            .Select(aug => aug.UserGroup!.NameAr)
                            .ToList(),
                        src.Notes,
                        CanModify: true,
                        IsAccountActivated: src.IsAccountActivated,
                        MustChangePassword: src.MustChangePassword,
                        IsProtected: src.IsProtected
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<AdminIdResolver>())
            .ForMember(d => d.TenantId, opt => opt.MapFrom<AdminTenantIdResolver>());
    }
}
