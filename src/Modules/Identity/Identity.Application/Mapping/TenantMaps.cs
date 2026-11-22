using AstraFlow.Mapper;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Tenant"/> detail and list projections using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class TenantMaps
{
    /// <summary>
    /// Maps a <see cref="TenantMapModel"/> to a <see cref="TenantMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial TenantMapDto ToDto(this TenantMapModel model);

    /// <summary>
    /// Maps a <see cref="TenantListMapModel"/> to a <see cref="TenantListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial TenantListMapDto ToListDto(this TenantListMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Tenant"/> entity into a flat <see cref="TenantMapModel"/>.
    /// </summary>
    public static TenantMapModel ToModel(this Tenant entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new TenantMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            Code = entity.Code,
            ParentTenantId = ids.Encrypt(entity.ParentTenantId),
            ParentTenantName = entity.ParentTenant?.Name,
            HierarchyLevel = entity.HierarchyLevel,
            Description = entity.Description,
            Address = entity.Address,
            IsActive = entity.IsActive,
            IsSuspended = entity.IsSuspended,
            SuspensionType = entity.SuspensionType,
            SuspensionReason = entity.SuspensionReason,
            CreatedAt = entity.CreatedAt,
            ChildCount = entity.ChildTenants?.Count ?? 0,
            AdminCount = entity.AdminRoles?.Count ?? 0,
            EditionName = entity.EditionName,
            EditionEndDate = entity.EditionEndDate,
            PrimaryDomain = entity.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
            DomainCount = entity.Domains?.Count ?? 0,
            CountryCode = entity.CountryCode,
            TimeZone = entity.TimeZone,
            TenantKind = entity.Kind.ToString(),
        };
    }

    /// <summary>
    /// Converts a domain <see cref="Tenant"/> entity into a flat <see cref="TenantListMapModel"/>.
    /// </summary>
    public static TenantListMapModel ToListModel(this Tenant entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new TenantListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            Code = entity.Code,
            ParentTenantName = entity.ParentTenant?.Name,
            HierarchyLevel = entity.HierarchyLevel,
            IsActive = entity.IsActive,
            EditionName = entity.EditionName,
            PrimaryDomain = entity.Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain,
            DomainCount = entity.Domains?.Count ?? 0,
            CountryCode = entity.CountryCode,
            TimeZone = entity.TimeZone,
            CreatedAt = entity.CreatedAt,
            IsSuspended = entity.IsSuspended,
            TenantKind = entity.Kind.ToString(),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Tenant"/> entity to <see cref="TenantResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static TenantResponse ToResponse(this Tenant entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new TenantResponse(
            dto.Id,
            dto.Name,
            dto.Code,
            dto.ParentTenantId,
            dto.ParentTenantName,
            dto.HierarchyLevel,
            dto.Description,
            dto.Address,
            dto.IsActive,
            dto.IsSuspended,
            dto.SuspensionType,
            dto.SuspensionReason,
            dto.CreatedAt,
            dto.ChildCount,
            dto.AdminCount,
            dto.EditionName,
            dto.EditionEndDate,
            PrimaryDomain: dto.PrimaryDomain,
            DomainCount: dto.DomainCount,
            CountryCode: dto.CountryCode,
            TimeZone: dto.TimeZone,
            TenantKind: dto.TenantKind
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Tenant"/> entity to <see cref="TenantListResponse"/> via <see cref="ToListDto"/>.
    /// </summary>
    public static TenantListResponse ToListResponse(this Tenant entity, SecureIdMapper ids)
    {
        var dto = entity.ToListModel(ids).ToListDto();
        return new TenantListResponse(
            dto.Id,
            dto.Name,
            dto.Code,
            dto.ParentTenantName,
            dto.HierarchyLevel,
            dto.IsActive,
            EditionName: dto.EditionName,
            PrimaryDomain: dto.PrimaryDomain,
            DomainCount: dto.DomainCount,
            CountryCode: dto.CountryCode,
            TimeZone: dto.TimeZone,
            CreatedAt: dto.CreatedAt,
            IsSuspended: dto.IsSuspended,
            TenantKind: dto.TenantKind
        );
    }
}
