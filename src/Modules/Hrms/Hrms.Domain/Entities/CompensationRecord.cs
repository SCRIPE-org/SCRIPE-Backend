using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Authoritative effective-dated employee compensation rate.
/// Represents agreed remuneration for a specified wage basis (Monthly, Daily, Hourly)
/// within a defined effective date interval.
/// </summary>
public class CompensationRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Logical reference to StaffMember.Id.</summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>The remuneration basis: Monthly, Daily, or Hourly.</summary>
    public WageBasis WageBasis { get; set; } = WageBasis.Monthly;

    /// <summary>Confidential base rate for the specified wage basis.</summary>
    [AuditRedacted]
    public decimal BaseRate { get; set; }

    /// <summary>ISO currency code (default: EGP).</summary>
    public string Currency { get; set; } = "EGP";

    /// <summary>Inclusive start date of this effective rate.</summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Optional inclusive end date. Null indicates ongoing active rate.</summary>
    public DateOnly? EffectiveTo { get; set; }

    /// <summary>Optional link to the contractual agreement snapshot.</summary>
    public Guid? SourceContractId { get; set; }

    /// <summary>Business reason or occasion for the rate change.</summary>
    public string? ChangeReason { get; set; }

    // Navigation properties within HRMS
    public virtual StaffMember? StaffMember { get; set; }
    public virtual EmploymentContract? SourceContract { get; set; }
}

