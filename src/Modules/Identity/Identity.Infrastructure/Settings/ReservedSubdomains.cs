namespace Identity.Infrastructure.Settings;

/// <summary>
/// Reserved subdomain list for tenant signup protection.
/// 
/// Prevents tenants from registering subdomains that could be confused
/// with system or infrastructure endpoints (e.g., api.scripe.app,
/// admin.scripe.app). These subdomains are permanently reserved and
/// cannot be claimed during tenant creation.
///
/// Config: appsettings.json → Signup.ReservedSubdomains (can override)
/// </summary>
public static class ReservedSubdomains
{
    /// <summary>
    /// HashSet for O(1) lookup of reserved subdomain prefixes.
    /// All entries are lowercase.
    /// </summary>
    public static readonly HashSet<string> Subdomains = new(StringComparer.OrdinalIgnoreCase)
    {
        // ── System / Infrastructure ──────────────────────────────
        "api",
        "app",
        "admin",
        "dashboard",
        "console",
        "portal",
        "panel",
        "manage",

        // ── Auth ─────────────────────────────────────────────────
        "login",
        "signin",
        "signup",
        "register",
        "auth",
        "sso",
        "oauth",
        "account",
        "accounts",
        "identity",

        // ── Email / Communications ───────────────────────────────
        "mail",
        "email",
        "smtp",
        "imap",
        "pop",
        "mx",
        "newsletter",
        "noreply",
        "notifications",
        "notify",

        // ── Infrastructure / DevOps ──────────────────────────────
        "cdn",
        "assets",
        "static",
        "media",
        "files",
        "uploads",
        "storage",
        "cache",
        "status",
        "health",
        "monitor",
        "monitoring",
        "logs",
        "metrics",

        // ── Networking ───────────────────────────────────────────
        "dns",
        "ns",
        "ns1",
        "ns2",
        "www",
        "ftp",
        "vpn",
        "proxy",

        // ── Development ──────────────────────────────────────────
        "dev",
        "staging",
        "test",
        "demo",
        "sandbox",
        "preview",
        "beta",
        "alpha",
        "canary",

        // ── Business ─────────────────────────────────────────────
        "support",
        "help",
        "docs",
        "documentation",
        "blog",
        "news",
        "press",
        "legal",
        "privacy",
        "terms",
        "billing",
        "payments",
        "checkout",
        "shop",
        "store",
        "marketplace",

        // ── Security ─────────────────────────────────────────────
        "security",
        "abuse",
        "spam",
        "phishing",
        "postmaster",
        "webmaster",
        "hostmaster",
        "root",

        // ── API versioning ───────────────────────────────────────
        "v1",
        "v2",
        "v3",
        "graphql",
        "rest",
        "websocket",
        "ws",
        "wss",

        // ── Brand protection ─────────────────────────────────────
        "scripe",
        "platform",
        "enterprise",
        "official",
        "internal",
        "corp",
        "corporate",
    };

    /// <summary>
    /// Check if a subdomain is reserved.
    /// </summary>
    /// <param name="subdomain">The subdomain to check (e.g., "api", "admin")</param>
    /// <returns>True if the subdomain is reserved and cannot be claimed.</returns>
    public static bool IsReserved(string subdomain)
    {
        if (string.IsNullOrWhiteSpace(subdomain))
            return true; // Empty subdomains are implicitly reserved

        return Subdomains.Contains(subdomain.Trim());
    }
}
