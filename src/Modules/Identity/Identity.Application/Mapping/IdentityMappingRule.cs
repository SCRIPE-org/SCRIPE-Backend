// FILE-EXCEPTION: file length
using System.Text.Json;
using AstraFlow.Mapper;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Defines utility methods and parameters for the Identity Mapping Rule component within the identity, billing, or system layers.
/// </summary>
public sealed class IdentityMappingRule : IDeclaredObjectMappingRule
{
    /// <summary>
    /// Explicit mapping pairs handled by this rule.
    /// ONLY pairs with complex logic (nested child mapping, recursive trees,
    /// multi-list computed fields, JSON deserialization) live here.
    ///
    /// Simple flat pairs (User→UserResponse, Permission→PermissionResponse, etc.)
    /// are served by <see cref="IdentityConventionProfile"/> via AstraFlow v1.6.0
    /// convention mapping — registering them here would cause a duplicate-pair startup error.
    /// </summary>
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        // ── Complex: nested AdminRoles + permission aggregation ────────────
        ObjectMappingPair.Create<AdminRole, AdminRoleResponse>(),
        ObjectMappingPair.Create<Admin, AdminResponse>(),
        ObjectMappingPair.Create<Admin, AdminListResponse>(),
        // ── Complex: nested RolePermissions (JSON deserialization) ─────────
        ObjectMappingPair.Create<RolePermission, RolePermissionResponse>(),
        ObjectMappingPair.Create<Role, RoleResponse>(),
        // ── Complex: Tenant tree (recursive ChildTenants), computed fields ─
        ObjectMappingPair.Create<Tenant, TenantResponse>(),
        ObjectMappingPair.Create<Tenant, TenantListResponse>(),
        ObjectMappingPair.Create<Tenant, TenantTreeNode>(),
        // NOTE: User→UserResponse, User→UserListResponse, Permission→PermissionResponse,
        // Permission→PermissionListResponse, Role→RoleListResponse, Role→RoleListItemResponse
        // have been MOVED to IdentityConventionProfile.
    ];

    private readonly SecureIdMapper _ids;

    public IdentityMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            AdminRole adminRole when destinationType == typeof(AdminRoleResponse) => ToAdminRole(
                adminRole
            ),
            Admin admin when destinationType == typeof(AdminResponse) => ToAdminResponse(
                admin,
                mapper
            ),
            Admin admin when destinationType == typeof(AdminListResponse) => ToAdminList(admin),
            RolePermission rolePermission when destinationType == typeof(RolePermissionResponse) =>
                ToRolePermission(rolePermission),
            Role role when destinationType == typeof(RoleResponse) => ToRoleResponse(role, mapper),
            Tenant tenant when destinationType == typeof(TenantResponse) => ToTenantResponse(
                tenant
            ),
            Tenant tenant when destinationType == typeof(TenantListResponse) => ToTenantList(
                tenant
            ),
            Tenant tenant when destinationType == typeof(TenantTreeNode) => ToTenantTreeNode(
                tenant,
                mapper
            ),
            _ => throw new InvalidOperationException(
                $"No Identity mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'."
            ),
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
            src.ExpiresAt
        );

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
                src.AdminRoles.Where(ar => !ar.IsDeleted).ToList()
            ),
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
                : (int?)
                    JsonSerializer
                        .Deserialize<List<string?>>(src.BackupCodesJson)
                        ?.Count(c => c != null),
            src.PasswordLastChanged.HasValue
                && (DateTime.UtcNow - src.PasswordLastChanged.Value).TotalDays > 90,
            src.PasswordLastChanged.HasValue
                ? Math.Max(0, 90 - (int)(DateTime.UtcNow - src.PasswordLastChanged.Value).TotalDays)
                : null,
            src.PasswordLastChanged,
            null,
            src.StaffCode ?? "#SCR-ADM-001",
            src.Bio,
            src.ClubAffiliation ?? src.Tenant?.Name ?? "Al-Ahly SC",
            src.ActiveBranchName ?? "Gezira Central Campus (HQ)",
            "Enterprise Ultra",
            src.IsAvailableForOperations,
            85,
            src.AdminSettingsJson
        );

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
                .Select(ar => ar.Role!.NameEn)
                .ToList(),
            src.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                .Select(ar => ar.Role!.NameAr)
                .ToList(),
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
        );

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
            src.CreatedAt
        );

    private UserListResponse ToUserList(User src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Username,
            src.FirstName,
            src.LastName,
            src.Email,
            src.IsActive
        );

    private RolePermissionResponse ToRolePermission(RolePermission src) =>
        new(
            _ids.Encrypt(src.PermissionId),
            $"{src.Permission.Resource}.{src.Permission.Action}",
            src.Permission.DescriptionEn,
            src.Permission.DescriptionAr,
            src.ScopeOverride ?? src.Permission.DefaultScope,
            src.RestrictedFieldsJson != null
                ? JsonSerializer.Deserialize<List<string>>(src.RestrictedFieldsJson)
                    ?? new List<string>()
                : new List<string>()
        );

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
                .Select(ugr => ugr.UserGroup!.NameEn)
                .ToList(),
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameAr)
                .ToList()
        );

    private RoleListResponse ToRoleList(Role src) =>
        new(
            _ids.Encrypt(src.Id),
            src.NameEn,
            src.Code,
            src.Tenant?.Name,
            src.IsSystem,
            src.RolePermissions.Count
        );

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
                .Select(ugr => ugr.UserGroup!.NameEn)
                .ToList(),
            src.UserGroupRoles.Where(ugr => !ugr.IsDeleted && ugr.UserGroup != null)
                .Select(ugr => ugr.UserGroup!.NameAr)
                .ToList()
        );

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
            src.DisplayOrder
        );

    private PermissionListResponse ToPermissionList(Permission src) =>
        new(
            _ids.Encrypt(src.Id),
            $"{src.Resource}.{src.Action}",
            src.DescriptionEn,
            src.DescriptionAr,
            src.Category
        );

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
            DomainCount: src.Domains?.Count ?? 0,
            CountryCode: src.CountryCode,
            TimeZone: src.TimeZone
        );

    private TenantListResponse ToTenantList(Tenant src) =>
        new(
            _ids.Encrypt(src.Id),
            src.Name,
            src.Code,
            src.ParentTenant?.Name,
            src.HierarchyLevel,
            src.IsActive,
            EditionName: src.EditionName,
            PrimaryDomain: src.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
            DomainCount: src.Domains?.Count ?? 0,
            CountryCode: src.CountryCode,
            TimeZone: src.TimeZone,
            CreatedAt: src.CreatedAt,
            IsSuspended: src.IsSuspended
        );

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
                src.ChildTenants != null ? src.ChildTenants.ToList() : new List<Tenant>()
            ),
        };
}
