namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Optional request body payload for <c>POST /api/v1/auth/{admin|user}/logout</c>.
/// Supports explicit <see cref="LogoutScope"/> (<c>"app"</c> vs <c>"central"</c>) so
/// workspace-local sign-outs preserve the central <c>scr.oidc.session</c> SSO cookie
/// unless a central-wide sign-out is requested (<c>GAP-05</c>).
/// </summary>
public sealed record LogoutRequest(string? RefreshToken = null, string? LogoutScope = null);
