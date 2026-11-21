using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Common;

/// <summary>
/// Canonical subdomain and tenant-code reservation and format policy for tenant signup and provisioning.
/// Consolidates built-in system/brand protection words with <c>Signup:ReservedSubdomains</c> configuration
/// so configured lists always extend (and never replace) the built-in reserved set.
/// </summary>
public static partial class ReservedSubdomainPolicy
{
    /// <summary>Configuration section path for additional deployment-specific reserved subdomains.</summary>
    public const string ConfigSectionPath = "Signup:ReservedSubdomains";

    /// <summary>
    /// Built-in permanently reserved subdomains and tenant codes (case-insensitive).
    /// </summary>
    public static IReadOnlySet<string> BuiltInReserved { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // System / Infrastructure
            "api",
            "app",
            "admin",
            "dashboard",
            "console",
            "portal",
            "panel",
            "manage",
            "system",
            "hub",
            // Auth
            "login",
            "signin",
            "signup",
            "register",
            "auth",
            "sso",
            "oauth",
            "saml",
            "oidc",
            "account",
            "accounts",
            "identity",
            "connect",
            // Email / Communications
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
            // Infrastructure / DevOps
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
            // Networking
            "dns",
            "ns",
            "ns1",
            "ns2",
            "www",
            "ftp",
            "vpn",
            "proxy",
            // Development
            "dev",
            "staging",
            "test",
            "demo",
            "sandbox",
            "preview",
            "beta",
            "alpha",
            "canary",
            // Business & Onboarding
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
            "onboarding",
            "welcome",
            "getting-started",
            // Security
            "security",
            "abuse",
            "spam",
            "phishing",
            "postmaster",
            "webmaster",
            "hostmaster",
            "root",
            // API versioning & Realtime
            "v1",
            "v2",
            "v3",
            "graphql",
            "rest",
            "websocket",
            "ws",
            "wss",
            "socket",
            "webhook",
            // Brand protection
            "scripe",
            "scripeapp",
            "scripe-app",
            "platform",
            "enterprise",
            "official",
            "internal",
            "corp",
            "corporate",
        };

    /// <summary>
    /// Normalizes a subdomain candidate using Unicode NFKC compatibility decomposition,
    /// trimming whitespace, and converting to lowercase invariant.
    /// </summary>
    /// <param name="candidate">Raw subdomain or tenant code candidate, or <c>null</c>.</param>
    /// <returns>The NFKC-normalized, trimmed, lowercase invariant string (or empty string if <c>null</c>).</returns>
    public static string Normalize(string? candidate) =>
        (candidate ?? string.Empty)
            .Normalize(NormalizationForm.FormKC)
            .Trim()
            .ToLowerInvariant();

    /// <summary>
    /// Validates whether a subdomain candidate matches 3-<paramref name="maxLength"/> lowercase
    /// alphanumeric characters or single hyphens, with no leading, trailing, or consecutive hyphens.
    /// </summary>
    /// <param name="candidate">Subdomain or tenant code candidate to validate.</param>
    /// <param name="maxLength">Maximum permitted normalized character length (must be at least 3; defaults to 30).</param>
    /// <returns><c>true</c> if the normalized candidate satisfies format rules; otherwise, <c>false</c>.</returns>
    public static bool IsValidFormat(string? candidate, int maxLength = 30)
    {
        if (maxLength < 3 || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        var normalized = Normalize(candidate);
        if (
            normalized.Length < 3
            || normalized.Length > maxLength
            || normalized.Contains("--", StringComparison.Ordinal)
        )
        {
            return false;
        }

        return SubdomainPattern().IsMatch(normalized);
    }

    /// <summary>
    /// Returns <c>true</c> when <paramref name="candidate"/> is blank, matches any built-in reserved word,
    /// or matches any entry configured under <c>Signup:ReservedSubdomains</c>.
    /// </summary>
    /// <param name="candidate">Subdomain or tenant code candidate to check.</param>
    /// <param name="configuration">Optional configuration source supplying additional <c>Signup:ReservedSubdomains</c> entries.</param>
    /// <returns><c>true</c> if the candidate is blank or reserved; otherwise, <c>false</c>.</returns>
    public static bool IsReserved(string? candidate, IConfiguration? configuration = null)
    {
        var normalized = Normalize(candidate);
        if (string.IsNullOrEmpty(normalized))
        {
            return true;
        }

        if (BuiltInReserved.Contains(normalized))
        {
            return true;
        }

        var configured = configuration?.GetSection(ConfigSectionPath).Get<string[]>();
        if (configured is not { Length: > 0 })
        {
            return false;
        }

        foreach (var entry in configured)
        {
            var normalizedEntry = Normalize(entry);
            if (
                !string.IsNullOrEmpty(normalizedEntry)
                && string.Equals(normalizedEntry, normalized, StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Builds the effective case-insensitive reserved set by unioning <see cref="BuiltInReserved"/>
    /// with any non-empty entries configured under <c>Signup:ReservedSubdomains</c>.
    /// </summary>
    /// <param name="configuration">Optional configuration source supplying additional <c>Signup:ReservedSubdomains</c> entries.</param>
    /// <returns>A case-insensitive read-only set of all reserved subdomains and tenant codes.</returns>
    public static IReadOnlySet<string> GetReservedSet(IConfiguration? configuration = null)
    {
        var configured = configuration?.GetSection(ConfigSectionPath).Get<string[]>();
        if (configured is not { Length: > 0 })
        {
            return BuiltInReserved;
        }

        var merged = new HashSet<string>(BuiltInReserved, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in configured)
        {
            var normalizedEntry = Normalize(entry);
            if (!string.IsNullOrEmpty(normalizedEntry))
            {
                merged.Add(normalizedEntry);
            }
        }

        return merged;
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]+[a-z0-9]$")]
    private static partial Regex SubdomainPattern();
}
