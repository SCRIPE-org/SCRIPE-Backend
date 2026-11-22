using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="SchedulableResource"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class SchedulableResourceMaps
{
    private const string CommercialReadinessNote =
        "Commercial booking readiness is not available yet — CatalogPricing (Slice C) has not been built.";

    /// <summary>
    /// Maps a <see cref="SchedulableResourceModel"/> to a <see cref="SchedulableResourceProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial SchedulableResourceProjection ToProjection(
        this SchedulableResourceModel model
    );

    /// <summary>
    /// Maps a <see cref="SchedulableResourceModel"/> to a <see cref="SchedulableResourceListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial SchedulableResourceListProjection ToListProjection(
        this SchedulableResourceModel model
    );

    /// <summary>Identity converter for <see cref="CapacityPolicyResponse"/> properties.</summary>
    public static CapacityPolicyResponse? IdentityCapacity(CapacityPolicyResponse? value) => value;

    /// <summary>Identity converter for <see cref="PublicationStatus"/> properties.</summary>
    public static PublicationStatus IdentityPublicationStatus(PublicationStatus value) => value;

    /// <summary>Identity converter for <see cref="BookingSlotPolicyResponse"/> properties.</summary>
    public static BookingSlotPolicyResponse? IdentitySlotPolicy(BookingSlotPolicyResponse? value) =>
        value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="SchedulableResource"/> entity into a flat <see cref="SchedulableResourceModel"/>.
    /// </summary>
    public static SchedulableResourceModel ToModel(
        this SchedulableResource entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        var capacity = entity.Capacity is null
            ? null
            : new CapacityPolicyResponse(
                entity.Capacity.AllocationMode,
                entity.Capacity.MaxConcurrentUsage,
                entity.Capacity.OverbookingAllowed
            );

        var slotPolicy = entity.SlotPolicy is null
            ? null
            : new BookingSlotPolicyResponse(
                entity.SlotPolicy.SlotDurationMinutes,
                entity.SlotPolicy.StartIncrementMinutes,
                entity.SlotPolicy.TimeZoneId,
                entity.SlotPolicy.AllowMultiSlot
            );

        return new SchedulableResourceModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            FacilityResourceProfileId = ids is not null
                ? ids.Encrypt(entity.FacilityResourceProfileId)
                : entity.FacilityResourceProfileId.ToString("D"),
            Name = entity.Name,
            Description = entity.Description,
            ParentSchedulableResourceId = entity.ParentSchedulableResourceId.HasValue
                ? (
                    ids is not null
                        ? ids.Encrypt(entity.ParentSchedulableResourceId.Value)
                        : entity.ParentSchedulableResourceId.Value.ToString("D")
                )
                : null,
            IsComposite = entity.IsComposite,
            NamedUnitLabel = entity.NamedUnitLabel,
            UnitCount = entity.UnitCount,
            Capacity = capacity,
            PublicationStatus = entity.PublicationStatus,
            PublishedAtUtc = entity.PublishedAtUtc,
            ArchivedAtUtc = entity.ArchivedAtUtc,
            CommercialReadinessNote = CommercialReadinessNote,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            SlotPolicy = slotPolicy,
            RowVersionBase64 = entity.RowVersion is not null
                ? Convert.ToBase64String(entity.RowVersion)
                : null,
            ImageUrl = entity.ImageUrl,
            PhotoMetadata = entity.PhotoMetadata,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="SchedulableResource"/> entity to <see cref="SchedulableResourceResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static SchedulableResourceResponse ToResponse(
        this SchedulableResource entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new SchedulableResourceResponse(
            dto.Id,
            dto.FacilityResourceProfileId,
            dto.Name,
            dto.Description,
            dto.ParentSchedulableResourceId,
            dto.IsComposite,
            dto.NamedUnitLabel,
            dto.UnitCount,
            dto.Capacity,
            dto.PublicationStatus,
            dto.PublishedAtUtc,
            dto.ArchivedAtUtc,
            dto.CommercialReadinessNote,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.SlotPolicy,
            dto.RowVersionBase64 is not null
                ? Convert.FromBase64String(dto.RowVersionBase64)
                : null,
            dto.ImageUrl,
            dto.PhotoMetadata
        );
    }

    /// <summary>
    /// Maps a domain <see cref="SchedulableResource"/> entity to <see cref="SchedulableResourceListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static SchedulableResourceListResponse ToListResponse(
        this SchedulableResource entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new SchedulableResourceListResponse(
            dto.Id,
            dto.FacilityResourceProfileId,
            dto.Name,
            dto.Description,
            dto.IsComposite,
            dto.PublicationStatus,
            dto.CreatedAt,
            dto.ImageUrl
        );
    }
}
