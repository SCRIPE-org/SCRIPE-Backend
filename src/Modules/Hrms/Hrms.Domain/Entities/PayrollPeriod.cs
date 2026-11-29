using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Monthly payroll cycle definition for an employer.
/// </summary>
public class PayrollPeriod : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Calendar year of the payroll period (e.g., 2026).</summary>
    public int Year { get; set; }

    /// <summary>Calendar month of the payroll period (1–12).</summary>
    public int Month { get; set; }

    /// <summary>Inclusive start date of the period.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Inclusive end date of the period.</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Display name for the period (e.g., "October 2026").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Period status (Open or Closed).</summary>
    public PayrollPeriodStatus Status { get; set; } = PayrollPeriodStatus.Open;

    // Navigation properties
    public virtual ICollection<PayrollRun> PayrollRuns { get; set; } = new List<PayrollRun>();
}

