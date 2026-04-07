using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Records platform commission/fees collected from Stripe Connect transactions.
/// Every user payment through a tenant's connected account generates a revenue record.
///
/// Used for:
/// - Platform revenue analytics (MRR/ARR)
/// - Tenant payout reconciliation
/// - Commission audit trail
/// </summary>
public class PlatformRevenueRecord : Entity<Guid>
{
    /// <summary>Tenant that received the payment.</summary>
    public Guid TenantId { get; set; }

    /// <summary>End-user who made the payment.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Associated user subscription.</summary>
    public Guid? UserSubscriptionId { get; set; }

    /// <summary>Stripe Charge or Payment Intent ID.</summary>
    [MaxLength(100)]
    public string StripeChargeId { get; set; } = string.Empty;

    /// <summary>Gross amount charged to the end-user.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal GrossAmount { get; set; }

    /// <summary>Platform fee amount collected.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal PlatformFeeAmount { get; set; }

    /// <summary>Net amount the tenant receives.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NetToTenant { get; set; }

    /// <summary>Currency of the transaction.</summary>
    public Currency Currency { get; set; }

    /// <summary>When the transaction occurred.</summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>Commission percentage applied.</summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal CommissionPercent { get; set; }

    /// <summary>Commission fixed amount applied.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal CommissionFixed { get; set; }

    /// <summary>Source of commission rate (PlatformDefault, TenantOverride, EditionOverride).</summary>
    [MaxLength(50)]
    public string CommissionSource { get; set; } = string.Empty;
}
