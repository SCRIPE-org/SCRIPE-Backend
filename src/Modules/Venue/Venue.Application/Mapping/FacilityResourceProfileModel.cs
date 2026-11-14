using Venue.Application.DTOs;

namespace Venue.Application.Mapping;

/// <summary>
/// Flat <see cref="Domain.Entities.FacilityResourceProfile"/> projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class FacilityResourceProfileModel
{
    public string Id { get; set; } = string.Empty;
    public string FacilityId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ResourceKindCode { get; set; } = string.Empty;
    public OperatingPolicyResponse? OperatingPolicy { get; set; }
    public IReadOnlyList<UsageTypeInput> UsageTypes { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? RowVersionBase64 { get; set; }
}
