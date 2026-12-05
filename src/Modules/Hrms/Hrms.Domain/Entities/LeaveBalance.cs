using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Authoritative annual leave balance record per employee and leave year.
/// Maintains statutory entitlement, opening balance, carryover, manual adjustments, and used charges.
/// </summary>
public class LeaveBalance : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Logical reference to the staff member (StaffMember.Id).
    /// </summary>
    public Guid StaffMemberId { get; set; }

    /// <summary>
    /// Calendar leave year (e.g. 2026).
    /// </summary>
    public int LeaveYear { get; set; }

    /// <summary>
    /// Calculated annual statutory or company policy entitlement days.
    /// </summary>
    public decimal EntitledDays { get; set; }

    /// <summary>
    /// Opening balance imported or established at the beginning of the year.
    /// </summary>
    public decimal OpeningBalanceDays { get; set; }

    /// <summary>
    /// Balance carried over from previous leave year.
    /// </summary>
    public decimal CarriedOverDays { get; set; }

    /// <summary>
    /// Net sum of authorized manual balance adjustments.
    /// </summary>
    public decimal AdjustedDays { get; set; }

    /// <summary>
    /// Cumulative sum of approved chargeable leave days used in this leave year.
    /// </summary>
    public decimal UsedDays { get; set; }

    /// <summary>
    /// Current net available remaining leave days.
    /// </summary>
    public decimal RemainingDays =>
        EntitledDays + OpeningBalanceDays + CarriedOverDays + AdjustedDays - UsedDays;

    // ── Statutory Evaluation Parameters ──────────────────────────────
    public int PriorServiceYears { get; set; }
    public bool HasVerifiedDisability { get; set; }
    public bool IsHazardousLocation { get; set; }
    public decimal? CompanyPolicyDaysOverride { get; set; }
    public string? EntitlementRuleApplied { get; set; }
    public bool RequiresReview { get; set; }
    public string? ReviewReason { get; set; }

    public void ApplyAdjustment(decimal amountDays)
    {
        AdjustedDays += amountDays;
    }

    public void SetOpeningBalance(decimal days)
    {
        OpeningBalanceDays = days;
    }

    public void DebitUsedDays(decimal days)
    {
        UsedDays += days;
    }

    public void RevertUsedDays(decimal days)
    {
        UsedDays = Math.Max(0, UsedDays - days);
    }

    public void SetEntitlement(
        decimal days,
        string rule,
        bool requiresReview = false,
        string? reviewReason = null
    )
    {
        EntitledDays = days;
        EntitlementRuleApplied = rule;
        RequiresReview = requiresReview;
        ReviewReason = reviewReason;
    }
}
