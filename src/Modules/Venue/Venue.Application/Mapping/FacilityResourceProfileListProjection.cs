using AstraFlow.Mapper;
using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.FacilityResourceProfile"/>.
/// </summary>
public class FacilityResourceProfileListProjection
{
    /// <summary>Gets or sets the encrypted facility resource profile identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted parent facility identifier.</summary>
    public string FacilityId { get; set; } = string.Empty;

    /// <summary>Gets or sets the profile code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the profile name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional profile description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the resource kind code.</summary>
    public string ResourceKindCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional operating policy configuration.</summary>
    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityOperatingPolicy)
    )]
    public OperatingPolicyResponse? OperatingPolicy { get; set; }

    /// <summary>Gets or sets the supported usage types.</summary>
    [AstraValueConverter(
        typeof(FacilityResourceProfileMaps),
        nameof(FacilityResourceProfileMaps.IdentityUsageTypes)
    )]
    public IReadOnlyList<UsageTypeInput> UsageTypes { get; set; } = [];
}
