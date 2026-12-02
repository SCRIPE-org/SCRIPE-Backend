using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="FacilityResourceProfile"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class FacilityResourceProfileMaps
{
    /// <summary>
    /// Maps a <see cref="FacilityResourceProfileModel"/> to a <see cref="FacilityResourceProfileProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FacilityResourceProfileProjection ToProjection(
        this FacilityResourceProfileModel model
    );

    /// <summary>
    /// Maps a <see cref="FacilityResourceProfileModel"/> to a <see cref="FacilityResourceProfileListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FacilityResourceProfileListProjection ToListProjection(
        this FacilityResourceProfileModel model
    );

    /// <summary>Identity converter for <see cref="OperatingPolicyResponse"/> properties.</summary>
    public static OperatingPolicyResponse? IdentityOperatingPolicy(
        OperatingPolicyResponse? value
    ) => value;

    /// <summary>Identity converter for <see cref="UsageTypeInput"/> collections.</summary>
    public static IReadOnlyList<UsageTypeInput> IdentityUsageTypes(
        IReadOnlyList<UsageTypeInput> value
    ) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="FacilityResourceProfile"/> entity into a flat <see cref="FacilityResourceProfileModel"/>.
    /// </summary>
    public static FacilityResourceProfileModel ToModel(
        this FacilityResourceProfile entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new FacilityResourceProfileModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            FacilityId = ids is not null
                ? ids.Encrypt(entity.FacilityId)
                : entity.FacilityId.ToString("D"),
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            ResourceKindCode = entity.ResourceKindCode,
            OperatingPolicy = MapOperatingPolicy(entity),
            UsageTypes = entity
                .UsageTypes.Select(u => new UsageTypeInput(
                    u.Code,
                    u.Label,
                    u.SportId.HasValue
                        ? (
                            ids is not null
                                ? ids.Encrypt(u.SportId.Value)
                                : u.SportId.Value.ToString("D")
                        )
                        : null
                ))
                .ToList(),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            RowVersionBase64 = entity.RowVersion is not null
                ? Convert.ToBase64String(entity.RowVersion)
                : null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="FacilityResourceProfile"/> entity to <see cref="FacilityResourceProfileResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static FacilityResourceProfileResponse ToResponse(
        this FacilityResourceProfile entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new FacilityResourceProfileResponse(
            dto.Id,
            dto.FacilityId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.ResourceKindCode,
            dto.OperatingPolicy,
            dto.UsageTypes,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.RowVersionBase64 is not null ? Convert.FromBase64String(dto.RowVersionBase64) : null
        );
    }

    /// <summary>
    /// Maps a domain <see cref="FacilityResourceProfile"/> entity to <see cref="FacilityResourceProfileListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static FacilityResourceProfileListResponse ToListResponse(
        this FacilityResourceProfile entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new FacilityResourceProfileListResponse(
            dto.Id,
            dto.FacilityId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.ResourceKindCode,
            dto.OperatingPolicy,
            dto.UsageTypes
        );
    }

    private static OperatingPolicyResponse? MapOperatingPolicy(FacilityResourceProfile entity) =>
        entity.OperatingPolicy is null
            ? null
            : new OperatingPolicyResponse(
                entity.OperatingPolicy.TimeZoneId,
                entity.OperatingPolicy.Days,
                entity.OperatingPolicy.OpensAt,
                entity.OperatingPolicy.ClosesAt,
                entity.OperatingPolicy.SetupBufferMinutes,
                entity.OperatingPolicy.CleanupBufferMinutes
            );
}
