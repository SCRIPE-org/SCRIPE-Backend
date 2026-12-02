using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions;

/// <summary>
/// Shared date/billing helpers used across all subscription command handlers.
/// Extracted from SubscriptionCommandHandlers.cs for SRP compliance.
/// </summary>
public static class SubscriptionDateHelper
{
    /// <summary>
    /// Auto-calculate EndDate from SubscriptionType + optional explicit date.
    /// Monthly→+1mo, Yearly→+1yr, Trial→+trialDuration (or custom), Lifetime→null.
    /// </summary>
    public static DateTime? CalculateEndDate(
        SubscriptionType type,
        DateTime? explicitEndDate = null,
        int trialDurationDays = 14
    )
    {
        var now = DateTime.UtcNow;
        return type switch
        {
            SubscriptionType.Monthly => now.AddMonths(1),
            SubscriptionType.Yearly => now.AddYears(1),
            SubscriptionType.Trial => explicitEndDate ?? now.AddDays(trialDurationDays),
            SubscriptionType.Lifetime => null,
            SubscriptionType.Free => null,
            SubscriptionType.AddOn => explicitEndDate,
            _ => explicitEndDate,
        };
    }

    /// <summary>
    /// Calculate renewal EndDate: extend from current EndDate (or now if null/past).
    /// </summary>
    public static DateTime? CalculateRenewalEndDate(
        SubscriptionType newType,
        DateTime? currentEndDate
    )
    {
        if (newType == SubscriptionType.Lifetime || newType == SubscriptionType.Free)
            return null; // Lifetime/Free = no end

        var baseDate =
            (currentEndDate.HasValue && currentEndDate.Value > DateTime.UtcNow)
                ? currentEndDate.Value
                : DateTime.UtcNow;

        return newType switch
        {
            SubscriptionType.Monthly => baseDate.AddMonths(1),
            SubscriptionType.Yearly => baseDate.AddYears(1),
            _ => baseDate.AddMonths(1),
        };
    }

    public static Error? ValidateBillingTypeAllowed(Edition edition, SubscriptionType type)
    {
        if (edition.IsContactSalesOnly)
        {
            if (type == SubscriptionType.Trial)
            {
                return edition.AllowTrial
                    ? null
                    : Error.Validation(
                        "BILLING_TYPE_NOT_ALLOWED",
                        "Trial subscriptions are not available for this edition."
                    );
            }
            return null;
        }

        return type switch
        {
            SubscriptionType.Monthly when !edition.AllowMonthly => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Monthly subscriptions are not available for this edition."
            ),
            SubscriptionType.Yearly when !edition.AllowYearly => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Yearly subscriptions are not available for this edition."
            ),
            SubscriptionType.Lifetime when !edition.AllowLifetime => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Lifetime subscriptions are not available for this edition."
            ),
            SubscriptionType.Trial when !edition.AllowTrial => Error.Validation(
                "BILLING_TYPE_NOT_ALLOWED",
                "Trial subscriptions are not available for this edition."
            ),
            SubscriptionType.Free => null,
            _ => null,
        };
    }

    /// <summary>Calculate pro-rata refund: (remaining days / total days) × TotalAmount.</summary>
    /// <param name="sub">The subscription to calculate refund for.</param>
    /// <param name="originalEndDate">The original end date BEFORE any mutation (e.g. setting EndDate = UtcNow on cancel).</param>
    public static decimal CalculateProRataRefund(
        TenantSubscription sub,
        DateTime? originalEndDate = null
    )
    {
        var endDate = originalEndDate ?? sub.EndDate;
        if (
            !endDate.HasValue
            || sub.Type == SubscriptionType.Lifetime
            || sub.Type == SubscriptionType.Free
        )
            return 0;
        var totalDays = (endDate.Value - sub.StartDate).TotalDays;
        if (totalDays <= 0)
            return 0;
        var remainingDays = Math.Max(0, (endDate.Value - DateTime.UtcNow).TotalDays);
        return Math.Round(sub.TotalAmount * (decimal)(remainingDays / totalDays), 2);
    }

    /// <summary>
    /// Resolves the final refund amount based on RefundType, custom amount, and auto-calculated pro-rata.
    /// Must be called BEFORE mutating EndDate on cancel.
    /// </summary>
    /// <param name="sub">The subscription.</param>
    /// <param name="refundType">None, Full, or ProRata.</param>
    /// <param name="customAmount">Optional custom refund amount (overrides pro-rata auto-calc).</param>
    /// <param name="originalEndDate">The subscription's original EndDate before any mutation.</param>
    public static decimal ResolveRefundAmount(
        TenantSubscription sub,
        RefundType refundType,
        decimal? customAmount = null,
        DateTime? originalEndDate = null
    )
    {
        if (refundType == RefundType.None)
            return 0;

        if (refundType == RefundType.Full)
            return sub.TotalAmount;

        if (customAmount.HasValue && customAmount.Value > 0)
        {
            // Do not clamp to TotalAmount. Admins can grant arbitrary custom refunds
            // (e.g. courtesy credits or compensating for other factors) even if
            // TotalAmount is $0.
            return Math.Round(customAmount.Value, 2);
        }

        // G7: Day-0 (within 1-hour) cancellation → ProRata refund is $0 to prevent abuse
        if (refundType == RefundType.ProRata)
        {
            var activeHours = (DateTime.UtcNow - sub.StartDate).TotalHours;
            if (activeHours < 1.0)
                return 0m; // Subscription active less than 1 hour → no refund
        }

        return CalculateProRataRefund(sub, originalEndDate);
    }
}
