namespace Finance.Domain.Entities;

public enum PaymentStatus
{
    Recorded = 0,
    PartiallyAllocated = 1,
    Allocated = 2,
    Voided = 3,
}

