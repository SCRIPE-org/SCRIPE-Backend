namespace Core.Domain.Enums;

/// <summary>
/// Authoritative settlement mode selected for a tenant commercial commitment.
/// </summary>
public enum CommercialSettlementMode
{
    /// <summary>Settled natively via SCRIPE Finance receivables and recorded payments.</summary>
    NativeFinance = 0,

    /// <summary>Settled outside SCRIPE Finance (external ERP, accounting, or POS) with explicit confirmation.</summary>
    ExternalSettlement = 1,

    /// <summary>Zero-price or non-commercial commitment requiring no financial settlement.</summary>
    FreeNonCommercial = 2,
}
