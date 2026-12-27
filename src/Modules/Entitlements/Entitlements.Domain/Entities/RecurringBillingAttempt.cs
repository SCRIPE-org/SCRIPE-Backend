using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Durable boundary around one recurring gateway charge cycle.
/// A unique idempotency key is committed before any remote charge is attempted.
/// </summary>
public class RecurringBillingAttempt : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }
    public Guid SubscriptionId { get; set; }
    public RecurringBillingSubjectType SubjectType { get; set; }
    public PaymentGatewayType Gateway { get; set; }

    [Required]
    [MaxLength(200)]
    public string IdempotencyKey { get; set; } = string.Empty;

    public DateTime BillingPeriodEndUtc { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    public Currency Currency { get; set; }
    public RecurringBillingAttemptStatus Status { get; set; }
    public int AttemptCount { get; set; }

    [MaxLength(255)]
    public string? GatewayOrderId { get; set; }

    [MaxLength(255)]
    public string? GatewayTransactionId { get; set; }

    [MaxLength(1000)]
    public string? FailureReason { get; set; }

    public DateTime? ChargeStartedAt { get; set; }
    public DateTime? LastReconciledAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

/// <summary>
/// Domain entity class representing a Recurring Billing Attempt Status record.
/// Inherits from AuditableEntity to track audit logs (CreatedAt, CreatedBy, UpdatedAt, UpdatedBy, IsDeleted) and optimistic concurrency fields.
/// </summary>
public enum RecurringBillingAttemptStatus
{
    Reserved = 0,
    OrderCreated = 1,
    Charging = 2,
    Succeeded = 3,
    Failed = 4,
    RequiresReview = 5,
}

/// <summary>
/// Domain entity class representing a Recurring Billing Subject Type record.
/// Inherits from AuditableEntity to track audit logs (CreatedAt, CreatedBy, UpdatedAt, UpdatedBy, IsDeleted) and optimistic concurrency fields.
/// </summary>
public enum RecurringBillingSubjectType
{
    TenantSubscription = 1,
    CustomerAccountSubscription = 2,
}
