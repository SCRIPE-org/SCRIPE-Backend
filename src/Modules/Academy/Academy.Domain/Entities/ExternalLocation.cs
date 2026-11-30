using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Unmanaged external training location (rented school pitch, public pool, community hall).
/// Completely decoupled from Venue module. Truthful availability disclaimer is mandated.
/// </summary>
public sealed class ExternalLocation : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Optional operational branch association (references OrganizationCore).
    /// </summary>
    public Guid? BranchId { get; set; }

    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;

    [AuditRedacted]
    public string? Address { get; set; }

    [AuditRedacted]
    public string? ContactName { get; set; }

    [AuditRedacted]
    public string? ContactPhone { get; set; }

    /// <summary>
    /// Truthful disclaimer regarding external unmanaged status.
    /// </summary>
    public string AvailabilityDisclaimer { get; set; } =
        "Externally managed - availability unverified";
}
