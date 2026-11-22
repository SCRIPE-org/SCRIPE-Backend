namespace Identity.Application.DTOs.Account;

/// <summary>
/// Time-bounded authority delegation record (feature-flagged in UI).
/// </summary>
/// <param name="Id">Unique identifier of the delegation record.</param>
/// <param name="GrantorAdminId">Identifier of the delegating administrator.</param>
/// <param name="GrantorName">Display name of the delegating administrator.</param>
/// <param name="DelegateAdminId">Identifier of the receiving delegate administrator.</param>
/// <param name="DelegateName">Display name of the receiving delegate administrator.</param>
/// <param name="DelegatedPermissions">Permission codes temporarily delegated.</param>
/// <param name="StartsAtUtc">UTC activation timestamp of the delegation.</param>
/// <param name="EndsAtUtc">UTC expiration timestamp of the delegation.</param>
/// <param name="Status">Lifecycle status (<c>Active</c>, <c>Scheduled</c>, <c>Expired</c>, or <c>Revoked</c>).</param>
/// <param name="Justification">Optional business justification note.</param>
public sealed record AccountDelegationItemDto(
    string Id,
    string GrantorAdminId,
    string GrantorName,
    string DelegateAdminId,
    string DelegateName,
    IReadOnlyList<string> DelegatedPermissions,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string? Justification
);
