namespace Marketplace.Domain.Services;

/// <summary>Pure gross/commission/net split math, kept dependency-free for direct unit testing.</summary>
/// <summary>
/// Represents the CommissionMath type.
/// </summary>
public static class CommissionMath
{
    /// <summary>
    /// Splits <paramref name="grossAmount"/> into the platform's commission cut and the
    /// developer's net payout, given a <paramref name="commissionRate"/> of 0.00-1.00.
    /// Rounds the commission first (2dp, currency-safe), then derives net as the exact
    /// remainder so the two always sum back to the original gross with no rounding gap.
    /// </summary>
    public static (decimal CommissionAmount, decimal NetAmount) Split(
        decimal grossAmount,
        decimal commissionRate
    )
    {
        if (grossAmount < 0)
            throw new ArgumentOutOfRangeException(
                nameof(grossAmount),
                "Gross amount cannot be negative."
            );
        if (commissionRate < 0m || commissionRate > 1m)
            throw new ArgumentOutOfRangeException(
                nameof(commissionRate),
                "Commission rate must be between 0.00 and 1.00."
            );

        var commissionAmount = Math.Round(
            grossAmount * commissionRate,
            2,
            MidpointRounding.AwayFromZero
        );
        var netAmount = grossAmount - commissionAmount;
        return (commissionAmount, netAmount);
    }
}
