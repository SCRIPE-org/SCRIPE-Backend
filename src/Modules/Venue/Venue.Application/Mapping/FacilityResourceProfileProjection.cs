using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.FacilityResourceProfile"/>.
/// </summary>
public class FacilityResourceProfileProjection
{
    public string Id { get; set; } = string.Empty;
    public string FacilityId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ResourceKindCode { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityOperatingPolicy)
    )]
    public OperatingPolicyResponse? OperatingPolicy { get; set; }

    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityUsageTypes)
    )]
    public IReadOnlyList<UsageTypeInput> UsageTypes { get; set; } = [];

    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    public string? RowVersionBase64 { get; set; }
}
