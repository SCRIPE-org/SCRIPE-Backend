using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>Explicit mapping rule for SchedulableResource entity DTOs.</summary>
/// <summary>
/// Represents the SchedulableResourceMappingRule type.
/// </summary>
public sealed class SchedulableResourceMappingRule : IDeclaredObjectMappingRule
{
    private const string CommercialReadinessNote =
        "Commercial booking readiness is not available yet — CatalogPricing (Slice C) has not been built.";

    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<Entity, SchedulableResourceResponse>(),
        ObjectMappingPair.Create<Entity, SchedulableResourceListResponse>(),
    ];

    private readonly SecureIdMapper _ids;

    public SchedulableResourceMappingRule(SecureIdMapper ids)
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
        if (source is not Entity entity)
        {
            return null;
        }

        if (destinationType == typeof(SchedulableResourceListResponse))
        {
            return new SchedulableResourceListResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.FacilityResourceProfileId),
                entity.Name,
                entity.Description,
                entity.IsComposite,
                entity.PublicationStatus,
                entity.CreatedAt,
                entity.ImageUrl
            );
        }

        if (destinationType == typeof(SchedulableResourceResponse))
        {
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

            return new SchedulableResourceResponse(
                _ids.Encrypt(entity.Id),
                _ids.Encrypt(entity.FacilityResourceProfileId),
                entity.Name,
                entity.Description,
                entity.ParentSchedulableResourceId.HasValue
                    ? _ids.Encrypt(entity.ParentSchedulableResourceId.Value)
                    : null,
                entity.IsComposite,
                entity.NamedUnitLabel,
                entity.UnitCount,
                capacity,
                entity.PublicationStatus,
                entity.PublishedAtUtc,
                entity.ArchivedAtUtc,
                CommercialReadinessNote,
                entity.CreatedAt,
                entity.ModifiedAt,
                slotPolicy,
                entity.RowVersion,
                entity.ImageUrl,
                entity.PhotoMetadata
            );
        }

        throw new InvalidOperationException(
            $"No SchedulableResource mapping from '{source.GetType().FullName}' to '{destinationType.FullName}'."
        );
    }
}
