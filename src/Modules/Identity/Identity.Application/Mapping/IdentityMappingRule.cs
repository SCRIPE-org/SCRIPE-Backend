using System.Text.Json;
using Core.Application.Mapping;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

public sealed class IdentityMappingRule : IObjectMappingRule
{
    private readonly EncryptedIdMapper _ids;

    public IdentityMappingRule(EncryptedIdMapper ids)
    {
        _ids = ids;
    }

    public bool CanMap(Type sourceType, Type destinationType) =>
        sourceType == typeof(AdminRole) && destinationType == typeof(AdminRoleResponse) ||
        sourceType == typeof(Admin) && destinationType == typeof(AdminResponse) ||
        sourceType == typeof(Admin) && destinationType == typeof(AdminListResponse) ||
        sourceType == typeof(User) && destinationType == typeof(UserResponse) ||
        sourceType == typeof(User) && destinationType == typeof(UserListResponse) ||
        sourceType == typeof(RolePermission) && destinationType == typeof(RolePermissionResponse) ||
        sourceType == typeof(Role) && destinationType == typeof(RoleResponse) ||
        sourceType == typeof(Role) && destinationType == typeof(RoleListResponse) ||
        sourceType == typeof(Role) && destinationType == typeof(RoleListItemResponse) ||
        sourceType == typeof(Permission) && destinationType == typeof(PermissionResponse) ||
        sourceType == typeof(Permission) && destinationType == typeof(PermissionListResponse) ||
        sourceType == typeof(Tenant) && destinationType == typeof(TenantResponse) ||
        sourceType == typeof(Tenant) && destinationType == typeof(TenantListResponse) ||
        sourceType == typeof(Tenant) && destinationType == typeof(TenantTreeNode);

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            AdminRole adminRole when destinationType == typeof(AdminRoleResponse) => ToAdminRole(adminRole),
            Admin admin when destinationType == typeof(AdminResponse) => ToAdminResponse(admin, mapper),
            Admin admin when destinationType == typeof(AdminListResponse) => ToAdminList(admin),
            User user when destinationType == typeof(UserResponse) => ToUserResponse(user),
            User user when destinationType == typeof(UserListResponse) => ToUserList(user),
            RolePermission rolePermission when destinationType == typeof(RolePermissionResponse) => ToRolePermission(rolePermission),
            Role role when destinationType == typeof(RoleResponse) => ToRoleResponse(role, mapper),
            Role role when destinationType == typeof(RoleListResponse) => ToRoleList(role),
            Role role when destinationType == typeof(RoleListItemResponse) => ToRoleListItem(role),
            Permission permission when destinationType == typeof(PermissionResponse) => ToPermission(permission),
            Permission permission when destinationType == typeof(PermissionListResponse) => ToPermissionList(permission),
            Tenant tenant when destinationType == typeof(TenantResponse) => ToTenantResponse(tenant),
            Tenant tenant when destinationType == typeof(TenantListResponse) => ToTenantList(tenant),
            Tenant tenant when destinationType == typeof(TenantTreeNode) => ToTenantTreeNode(tenant, mapper),
            _ => throw new InvalidOperationException(
                $"No Identity mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'.")
        };
    }

    private AdminRoleResponse ToAdminRole(AdminRole src) =>
        new(
            _ids.Encrypt(src.RoleId),
            src.Role?.NameEn ?? string.Empty,
            src.Role?.NameAr ?? string.Empty,
            src.Role?.Code ?? string.Empty,
            _ids.Encrypt(src.TenantId),
            src.Tenant?.Name,
            src.InheritToChildren,
            src.ExpiresAt);

    private AdminResponse ToAdminResponse(Admin src, IMapper mapper) =>
        new(
            _ids.Encrypt(src.Id),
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
            mapper.Map<IReadOnlyList<AdminRoleResponse>>(
                src.AdminRoles.Where(ar => !ar.IsDeleted).ToList()),
            src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .SelectMany(ar => ar.Role?.RolePermissions ?? [])
                .Where(rp => rp.Permission != null)
                .Select(rp => rp.Permission.PermissionCode)
                .Distinct()
                .OrderBy(p => p)
                .ToList(),
            _ids.Encrypt(src.TenantId),
            src.Tenant?.Name,
            src.IsSuperAdmin,
            src.IsProtected,
            src.IsAccountActivated,
            src.MustChangePassword,
            src.IsTwoFactorEnabled,
            string.IsNullOrEmpty(src.BackupCodesJson)
                ? null
                : (int?)JsonSerializer.Deserialize<List<string?>>(src.BackupCodesJson)?.Count(c => c != null),
            src.PasswordLastChanged.HasValue &&
                (DateTime.UtcNow - src.PasswordLastChanged.Value).TotalDays > 90,
            src.PasswordLastChanged.HasValue
                ? Math.Max(0, 90 - (int)(DateTime.UtcNow - src.PasswordLastChanged.Value).TotalDays)
                : null,
            src.PasswordLastChanged);

    private AdminListResponse ToAdminList(Admin src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Username,
            src.FirstName,
            src.LastName,
            src.PhoneNumber,
            src.Email,
            src.ProfileImageUrl,
            src.IsActive,
            src.LastLoginAt,
            src.CreatedAt,
            _ids.Encrypt(src.TenantId),
            src.Tenant?.Name,
            src.IsSuperAdmin,
            src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameEn).ToList(),
            src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameAr).ToList(),
            src.AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                .Select(aug => aug.UserGroup!.NameEn).ToList(),
            src.AdminUserGroups.Where(aug => !aug.IsDeleted && aug.UserGroup != null)
                .Select(aug => aug.UserGroup!.NameAr).ToList(),
            src.Notes,
            CanModify: true,
            IsAccountActivated: src.IsAccountActivated,
            MustChangePassword: src.MustChangePassword,
            IsProtected: src.IsProtected);

    private UserResponse ToUserResponse(User src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Username,
            src.FirstName,
            src.LastName,
            src.MiddleName,
            src.Email,
            src.IsEmailVerified,
            src.PhoneNumber,
            src.IsPhoneVerified,
            src.BirthDate,
            src.Gender,
            src.ImagePath,
            src.Country,
            src.Government,
            src.City,
            src.IsActive,
            src.LastLoginAt,
            src.CreatedAt);

    private UserListResponse ToUserList(User src) =>
        new(_ids.Encrypt(src.Id), src.Username, src.FirstName, src.LastName, src.Email, src.IsActive);

    private RolePermissionResponse ToRolePermission(RolePermission src) =>
        new(
            _ids.Encrypt(src.PermissionId),
            $"{src.Permission.Resource}.{src.Permission.Action}",
            src.Permission.DescriptionEn,
            src.Permission.DescriptionAr,
            src.ScopeOverride ?? src.Permission.DefaultScope,
            src.RestrictedFieldsJson != null
                ? JsonSerializer.Deserialize<List<string>>(src.RestrictedFieldsJson) ?? new List<string>()
                : new List<string>());

    private RoleResponse ToRoleResponse(Role src, IMapper mapper) =>
        new(
            _ids.Encrypt(src.Id),
            src.NameEn,
            src.NameAr,
            src.Code,
            src.DescriptionEn,
            src.DescriptionAr,
            _ids.Encrypt(src.TenantId),
            src.Tenant?.Name,
            src.IsSystem,
            src.Priority,
            src.IsActive,
            src.CreatedAt,
            mapper.Map<IReadOnlyList<RolePermissionResponse>>(src.RolePermissions),
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameEn).ToList(),
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameAr).ToList());

    private RoleListResponse ToRoleList(Role src) =>
        new(
            _ids.Encrypt(src.Id),
            src.NameEn,
            src.Code,
            src.Tenant?.Name,
            src.IsSystem,
            src.RolePermissions.Count);

    private RoleListItemResponse ToRoleListItem(Role src) =>
        new(
            _ids.Encrypt(src.Id),
            src.NameEn,
            src.NameAr,
            src.Code,
            src.DescriptionEn,
            src.DescriptionAr,
            _ids.Encrypt(src.TenantId),
            src.Tenant?.Name,
            src.IsSystem,
            src.Priority,
            src.IsActive,
            src.CreatedAt,
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameEn).ToList(),
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameAr).ToList());

    private PermissionResponse ToPermission(Permission src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Resource,
            src.Action,
            $"{src.Resource}.{src.Action}",
            src.DefaultScope,
            src.DescriptionEn,
            src.DescriptionAr,
            src.NameEn,
            src.NameAr,
            src.Category,
            src.DisplayOrder);

    private PermissionListResponse ToPermissionList(Permission src) =>
        new(
            _ids.Encrypt(src.Id),
            $"{src.Resource}.{src.Action}",
            src.DescriptionEn,
            src.DescriptionAr,
            src.Category);

    private TenantResponse ToTenantResponse(Tenant src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.Code,
            _ids.Encrypt(src.ParentTenantId),
            src.ParentTenant?.Name,
            src.HierarchyLevel,
            src.Description,
            src.Address,
            src.IsActive,
            src.IsSuspended,
            src.SuspensionType,
            src.SuspensionReason,
            src.CreatedAt,
            src.ChildTenants?.Count ?? 0,
            src.AdminRoles?.Count ?? 0,
            src.EditionName,
            src.EditionEndDate,
            PrimaryDomain: src.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
            DomainCount: src.Domains?.Count ?? 0);

    private TenantListResponse ToTenantList(Tenant src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.Code,
            src.ParentTenant?.Name,
            src.HierarchyLevel,
            src.IsActive,
            PrimaryDomain: src.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
            DomainCount: src.Domains?.Count ?? 0);

    private TenantTreeNode ToTenantTreeNode(Tenant src, IMapper mapper) =>
        new()
        {
            Id = _ids.Encrypt(src.Id),
            Name = src.Name,
            Code = src.Code,
            Level = src.HierarchyLevel,
            IsActive = src.IsActive,
            Description = src.Description,
            ParentId = _ids.Encrypt(src.ParentTenantId),
            EditionName = src.EditionName,
            EditionEndDate = src.EditionEndDate,
            IsSuspended = src.IsSuspended,
            SuspensionType = src.SuspensionType,
            SuspensionReason = src.SuspensionReason,
            Children = mapper.Map<List<TenantTreeNode>>(
                src.ChildTenants != null ? src.ChildTenants.ToList() : new List<Tenant>())
        };
}
