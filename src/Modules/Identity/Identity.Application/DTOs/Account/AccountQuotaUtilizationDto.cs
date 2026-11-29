namespace Identity.Application.DTOs.Account;

/// <summary>
/// Live Tenant/Organization resource quota gauge item (-1 Limit = Unlimited).
/// </summary>
/// <param name="QuotaCode">Canonical quota identifier.</param>
/// <param name="DisplayName">Human-readable quota display title.</param>
/// <param name="CurrentUsage">Current consumed quota units.</param>
/// <param name="Limit">Configured maximum limit (<c>-1</c> denotes unlimited).</param>
/// <param name="IsUnlimited">Whether the quota is unlimited.</param>
/// <param name="UnitLabel">Unit label displayed beside usage counts.</param>
public sealed record AccountQuotaUtilizationDto(
    string QuotaCode,
    string DisplayName,
    int CurrentUsage,
    int Limit,
    bool IsUnlimited,
    string UnitLabel,
    string? Source = null
);
