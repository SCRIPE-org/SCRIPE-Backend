using System.Text.Json;
using AstraFlow.Mapper;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail mapper for <see cref="Admin"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class UserMaps
{
    /// <summary>
    /// Maps an <see cref="UserMapModel"/> to an <see cref="AdminMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial UserMapDto ToDto(this UserMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="int"/>.
    /// </summary>
    public static int? IdentityNullableInt(int? value) => value;

    /// <summary>
    /// Identity converter for role response collections.
    /// </summary>
    public static IReadOnlyList<UserRoleResponse> IdentityRoles(
        IReadOnlyList<UserRoleResponse> value
    ) => value;

    /// <summary>
    /// Identity converter for string lists.
    /// </summary>
    public static IReadOnlyList<string> IdentityStrings(IReadOnlyList<string> value) => value;

    /// <summary>
    /// Identity converter for restricted field maps.
    /// </summary>
    public static IReadOnlyDictionary<string, List<string>>? IdentityRestrictedFields(
        IReadOnlyDictionary<string, List<string>>? value
    ) => value;

    /// <summary>
    /// Converts a domain <see cref="Admin"/> entity into a flat <see cref="UserMapModel"/>.
    /// </summary>
    public static UserMapModel ToModel(
        this global::Identity.Domain.Entities.User entity,
        SecureIdMapper ids,
        IMapper mapper
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(mapper);

        return new UserMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Username = entity.Username,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            PhoneNumber = entity.PhoneNumber,
            Email = entity.Email,
            ProfileImageUrl = entity.ProfileImageUrl,
            IsActive = entity.IsActive,
            LastLoginAt = entity.LastLoginAt,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            Notes = entity.Notes,
            Roles = mapper.Map<IReadOnlyList<UserRoleResponse>>(
                entity.UserRoles.Where(ar => !ar.IsDeleted).ToList()
            ),
            Permissions = entity
                .UserRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                .SelectMany(ar => ar.Role?.RolePermissions ?? [])
                .Where(rp => rp.Permission != null)
                .Select(rp => rp.Permission.PermissionCode)
                .Distinct()
                .OrderBy(p => p)
                .ToList(),
            TenantId = ids.Encrypt(entity.TenantId),
            TenantName = entity.Tenant?.Name,
            IsSuperAdmin = entity.IsSuperAdmin,
            IsProtected = entity.IsProtected,
            IsAccountActivated = entity.IsAccountActivated,
            IsTwoFactorEnabled = entity.IsTwoFactorEnabled,
            BackupCodesRemaining = string.IsNullOrEmpty(entity.BackupCodesJson)
                ? null
                : (int?)
                    JsonSerializer
                        .Deserialize<List<string?>>(entity.BackupCodesJson)
                        ?.Count(c => c != null),
            RestrictedFields = null,
            StaffCode = entity.StaffCode,
            Bio = entity.Bio,
            ClubAffiliation = entity.ClubAffiliation ?? entity.Tenant?.Name,
            ActiveBranchName = entity.ActiveBranchName,
            EditionName = null,
            IsAvailableForOperations = entity.IsAvailableForOperations,
            SecurityScore = 0,
            AdminSettingsJson = entity.AdminSettingsJson,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Admin"/> entity to <see cref="AdminResponse"/> via <see cref="ToDto"/>,
    /// explicitly hydrating sensitive credential-lifecycle metadata outside the generated mapper.
    /// </summary>
    public static UserResponse ToResponse(
        this global::Identity.Domain.Entities.User entity,
        SecureIdMapper ids,
        IMapper mapper,
        int? passwordExpiryDays = null
    )
    {
        var dto = entity.ToModel(ids, mapper).ToDto();
        var effectiveExpiryDays = passwordExpiryDays ?? entity.Tenant?.Settings?.PasswordExpiryDays;
        var isPasswordExpired =
            entity.PasswordLastChanged.HasValue
            && effectiveExpiryDays is > 0
            && (DateTime.UtcNow - entity.PasswordLastChanged.Value).TotalDays
                > effectiveExpiryDays.Value;
        int? daysUntilPasswordExpiry =
            entity.PasswordLastChanged.HasValue && effectiveExpiryDays is > 0
                ? Math.Max(
                    0,
                    effectiveExpiryDays.Value
                        - (int)(DateTime.UtcNow - entity.PasswordLastChanged.Value).TotalDays
                )
                : null;

        return new UserResponse(
            dto.Id,
            dto.Username,
            dto.FirstName,
            dto.LastName,
            dto.PhoneNumber,
            dto.Email,
            dto.ProfileImageUrl,
            dto.IsActive,
            dto.LastLoginAt,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.Notes,
            dto.Roles,
            dto.Permissions,
            dto.TenantId,
            dto.TenantName,
            dto.IsSuperAdmin,
            dto.IsProtected,
            dto.IsAccountActivated,
            entity.MustChangePassword,
            dto.IsTwoFactorEnabled,
            dto.BackupCodesRemaining,
            isPasswordExpired,
            daysUntilPasswordExpiry,
            entity.PasswordLastChanged,
            dto.RestrictedFields,
            dto.StaffCode,
            dto.Bio,
            dto.ClubAffiliation,
            dto.ActiveBranchName,
            dto.EditionName,
            dto.IsAvailableForOperations,
            dto.SecurityScore,
            dto.AdminSettingsJson
        );
    }
}
