namespace Core.Domain.Enums;

/// <summary>
/// Lifecycle status for a commitment governed by <see cref="CommercialSettlementMode.ExternalSettlement"/>.
/// </summary>
public enum ExternalSettlementStatus
{
    /// <summary>Not applicable because settlement is native or non-commercial.</summary>
    NotApplicable = 0,

    /// <summary>Awaiting an explicit external settlement reference confirmation.</summary>
    PendingExternalReference = 1,

    /// <summary>Explicitly confirmed against an external settlement reference.</summary>
    ExternallyConfirmed = 2,
}
