using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Finance.Domain.Accounting;

namespace Finance.Domain.Entities;

/// <summary>A legal-entity scoped fiscal accounting period with open/closed/locked posting lifecycle.</summary>
public class AccountingPeriod : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Version { get; set; } = 1;

    [Required]
    public Guid LegalEntityId { get; set; }

    [Required]
    public string Code { get; set; } = null!;

    [Required]
    public string NameEn { get; set; } = null!;

    [Required]
    public string NameAr { get; set; } = null!;

    [Required]
    public int FiscalYear { get; set; }

    [Required]
    public int PeriodNumber { get; set; }

    [Required]
    public DateOnly StartDate { get; set; }

    [Required]
    public DateOnly EndDate { get; set; }

    [Required]
    public AccountingPeriodStatus Status { get; set; } = AccountingPeriodStatus.Open;

    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? LockedAt { get; set; }
    public Guid? LockedBy { get; set; }

    /// <summary>Returns true when period metadata/dates can be edited or entries posted.</summary>
    public bool IsOpenForPosting => Status == AccountingPeriodStatus.Open && !IsDeleted;

    /// <summary>Transitions an Open period to Closed.</summary>
    public bool TryClose(Guid? actorUserId, DateTime utcNow)
    {
        if (Status != AccountingPeriodStatus.Open)
        {
            return false;
        }

        Status = AccountingPeriodStatus.Closed;
        ClosedAt = utcNow;
        ClosedBy = actorUserId;
        return true;
    }

    /// <summary>Reopens a Closed (not Locked) period to Open.</summary>
    public bool TryReopen()
    {
        if (Status != AccountingPeriodStatus.Closed)
        {
            return false;
        }

        Status = AccountingPeriodStatus.Open;
        ClosedAt = null;
        ClosedBy = null;
        return true;
    }

    /// <summary>Permanently locks an Open or Closed period.</summary>
    public bool TryLock(Guid? actorUserId, DateTime utcNow)
    {
        if (Status == AccountingPeriodStatus.Locked)
        {
            return false;
        }

        if (Status == AccountingPeriodStatus.Open)
        {
            ClosedAt = utcNow;
            ClosedBy = actorUserId;
        }

        Status = AccountingPeriodStatus.Locked;
        LockedAt = utcNow;
        LockedBy = actorUserId;
        return true;
    }
}
