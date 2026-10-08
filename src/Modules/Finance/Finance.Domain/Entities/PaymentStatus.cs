namespace Finance.Domain.Entities;

/// <summary>
/// Represents the PaymentStatus type.
/// </summary>
public enum PaymentStatus
{
    Recorded = 0,
    PartiallyAllocated = 1,
    Allocated = 2,
    Voided = 3,
}

