namespace Identity.Application.Abstractions;

/// <summary>
/// Opaque single-use handoff pair minted for browser redirect redemption at
/// <c>POST /api/v1/auth/sso/handoff</c>.
/// </summary>
/// <param name="Code">256-bit single-use handoff code passed in query string.</param>
/// <param name="State">256-bit CSPRNG handoff state verified in constant time upon redemption.</param>
/// <param name="ExpiresAtUtc">UTC expiration instant (up to 120 seconds, capped by token expiry for completed logins).</param>
public sealed record IssuedHandoffHandle(string Code, string State, DateTime ExpiresAtUtc);
