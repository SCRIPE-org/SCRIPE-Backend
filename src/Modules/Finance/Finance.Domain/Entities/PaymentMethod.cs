namespace Finance.Domain.Entities;

/// <summary>
/// Represents the PaymentMethod type.
/// </summary>
public enum PaymentMethod
{
    Cash = 0,
    Card = 1,
    POS = 2,
    BankTransfer = 3,
    Other = 4,
}
