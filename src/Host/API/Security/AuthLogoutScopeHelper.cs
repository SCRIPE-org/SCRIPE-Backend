using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace API.Security;

/// <summary>
/// Resolves split logout scope (<c>"app"</c> vs <c>"central"</c>) consistently between auth
/// controllers and <c>CookieAuthMiddleware</c> so workspace-level logouts preserve the central
/// <c>scr.oidc.session</c> cookie unless <c>logoutScope: "central"</c> is requested (<c>GAP-05</c>).
/// </summary>
internal static class AuthLogoutScopeHelper
{
    internal const string ClearOidcSessionItemKey = "Scripe.Auth.ClearOidcSession";
    internal const string PreserveOidcSessionItemKey = "Scripe.Auth.PreserveOidcSession";

    internal static bool ShouldClearOidcSession(
        string? logoutScope,
        IOptions<CentralFederationOptions>? federationOptions
    ) => ShouldClearOidcSession(logoutScope, federationOptions?.Value.Enabled == true);

    internal static bool ShouldClearOidcSession(string? logoutScope, bool centralFederationEnabled)
    {
        if (!string.IsNullOrWhiteSpace(logoutScope))
        {
            var normalized = logoutScope.Trim();
            if (string.Equals(normalized, "central", StringComparison.OrdinalIgnoreCase))
                return true;

            if (string.Equals(normalized, "app", StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Default: preserve scr.oidc.session when central SSO federation is active ("app" scope);
        // retain legacy clear-both behavior when central federation is disabled.
        return !centralFederationEnabled;
    }
}
