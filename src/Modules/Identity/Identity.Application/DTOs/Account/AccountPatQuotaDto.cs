namespace Identity.Application.DTOs.Account;

/// <summary>
/// Tenant Personal Access Token (PAT) quota allowance and live utilization summary.
/// </summary>
/// <param name="ActiveCount">Current count of active Personal Access Tokens.</param>
/// <param name="MaxLimit">Configured maximum tokens (<c>-1</c> denotes unlimited).</param>
/// <param name="IsUnlimited">Whether token issuance has no finite quota ceiling.</param>
/// <param name="Remaining">Remaining issuable tokens, or <c>null</c> when unlimited.</param>
/// <param name="IsEnabled">Whether PAT issuance is enabled by tenant entitlements.</param>
public sealed record AccountPatQuotaDto(
    int ActiveCount,
    int MaxLimit,
    bool IsUnlimited,
    int? Remaining,
    bool IsEnabled
);
