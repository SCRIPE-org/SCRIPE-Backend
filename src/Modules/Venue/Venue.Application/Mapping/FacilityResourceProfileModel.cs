using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.FacilityResourceProfile"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class FacilityResourceProfileModel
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
    public OperatingPolicyResponse? OperatingPolicy { get; set; }

    /// <summary>Gets or sets the supported usage types.</summary>
    public IReadOnlyList<UsageTypeInput> UsageTypes { get; set; } = [];

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the optional UTC last modification timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the base64-encoded optimistic concurrency row version token.</summary>
    public string? RowVersionBase64 { get; set; }
}
