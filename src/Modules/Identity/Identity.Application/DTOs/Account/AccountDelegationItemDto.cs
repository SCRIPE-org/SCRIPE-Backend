namespace Identity.Application.DTOs.Account;

/// <summary>
/// Time-bounded authority delegation record (feature-flagged in UI).
/// </summary>
/// <param name="Id">Unique identifier of the delegation record.</param>
/// <param name="GrantorUserId">Identifier of the delegating operator.</param>
/// <param name="GrantorName">Display name of the delegating operator.</param>
/// <param name="DelegateUserId">Identifier of the receiving delegate operator.</param>
/// <param name="DelegateName">Display name of the receiving delegate operator.</param>
/// <param name="DelegatedPermissions">Permission codes temporarily delegated.</param>
/// <param name="StartsAtUtc">UTC activation timestamp of the delegation.</param>
/// <param name="EndsAtUtc">UTC expiration timestamp of the delegation.</param>
/// <param name="Status">Lifecycle status (<c>Active</c>, <c>Scheduled</c>, <c>Expired</c>, or <c>Revoked</c>).</param>
/// <param name="Justification">Optional business justification note.</param>
public sealed record AccountDelegationItemDto(
    string Id,
    string GrantorUserId,
    string GrantorName,
    string DelegateUserId,
    string DelegateName,
    IReadOnlyList<string> DelegatedPermissions,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string? Justification
);
