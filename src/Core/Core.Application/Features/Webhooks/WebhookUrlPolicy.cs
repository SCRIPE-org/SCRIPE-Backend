using System.Net;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Single source of truth for the structural (non-I/O) part of "is this a valid webhook
/// URL" — scheme and literal always-blocked hosts.
///
/// Before this existed, three call sites disagreed: the frontend form allowed
/// `https://*` OR `http://localhost*`, the backend creation/update validators allowed any
/// `http`/`https` URL with no host restriction, and <c>WebhookDeliveryEngine</c>'s delivery-time
/// check required `https` only and always rejected localhost/loopback hosts (even under
/// https). Every actual delivery attempt is governed by the delivery-time check, so a URL
/// that passed creation (or the frontend's own "http://localhost allowed for dev" copy)
/// could still fail every subsequent Test-ping/real delivery — confusing, though not a
/// security hole (the strictest check always wins at delivery time).
///
/// This type is intentionally scheme+host-only and does NOT perform DNS resolution or
/// private-IP checks — that additional check is delivery-time-only (requires I/O, and a
/// hostname's resolution can change over time independent of the URL string itself), and
/// stays in <c>WebhookDeliveryEngine.IsAllowedWebhookUrlAsync</c>, which calls into
/// <see cref="TryValidate"/> for the structural part instead of duplicating it.
/// </summary>
public static class WebhookUrlPolicy
{
    /// <summary>
    /// Hosts that are never a valid webhook destination regardless of scheme. Matches
    /// <c>WebhookDeliveryEngine</c>'s pre-existing literal host block exactly.
    /// </summary>
    public static readonly IReadOnlySet<string> AlwaysBlockedHosts = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "localhost",
        "127.0.0.1",
        "::1",
        "0.0.0.0",
    };

    /// <summary>
    /// True if <paramref name="url"/> is an absolute HTTPS URL whose host is not one of
    /// <see cref="AlwaysBlockedHosts"/>. Does not perform DNS resolution.
    /// </summary>
    public static bool IsStructurallyValid(string? url) => TryValidate(url, out _);

    /// <summary>
    /// Same check as <see cref="IsStructurallyValid"/>, additionally handing back the parsed
    /// <see cref="Uri"/> on success so callers that need the host (e.g. for further,
    /// I/O-based checks) don't have to re-parse it.
    /// </summary>
    public static bool TryValidate(string? url, out Uri? uri)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttps)
            return false;

        if (IsAlwaysBlockedHost(uri.Host))
            return false;

        return true;
    }

    /// <summary>
    /// True if <paramref name="host"/> (as returned by <see cref="Uri.Host"/>) matches
    /// <see cref="AlwaysBlockedHosts"/> or is otherwise a loopback address.
    ///
    /// <see cref="Uri.Host"/> returns IPv6 literals WITH their brackets (e.g. "[::1]", not
    /// "::1") — a plain <see cref="AlwaysBlockedHosts"/> set lookup on the bracketed form
    /// would silently miss "https://[::1]/...", so the bracket form is stripped before the
    /// set check. Beyond the exact literals in the set, any other spelling of the IPv6
    /// loopback address (e.g. the zero-compressed "::1" vs. the fully expanded
    /// "0:0:0:0:0:0:0:1") is caught by parsing the host as an <see cref="IPAddress"/> and
    /// checking <see cref="IPAddress.IsLoopback"/> — still zero I/O, unlike the DNS-based
    /// private-IP sweep that stays delivery-time-only in WebhookDeliveryEngine.
    /// </summary>
    private static bool IsAlwaysBlockedHost(string host)
    {
        var unbracketed =
            host.Length > 1 && host[0] == '[' && host[^1] == ']' ? host[1..^1] : host;

        if (AlwaysBlockedHosts.Contains(unbracketed))
            return true;

        return IPAddress.TryParse(unbracketed, out var ip) && IPAddress.IsLoopback(ip);
    }
}
