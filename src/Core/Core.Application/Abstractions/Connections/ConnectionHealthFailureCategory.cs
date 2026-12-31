namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Normalized, secret-free failure taxonomy for connector health observations.
/// </summary>
public enum ConnectionHealthFailureCategory
{
    /// <summary>No failure observed.</summary>
    None = 0,

    /// <summary>Upstream timeout or cancelled attempt.</summary>
    Timeout = 1,

    /// <summary>Provider HTTP 429 rate-limit response.</summary>
    RateLimited = 2,

    /// <summary>Provider HTTP 5xx or service unavailability.</summary>
    ProviderUnavailable = 3,

    /// <summary>Provider rejected credentials or permissions (401/403).</summary>
    AuthRejected = 4,

    /// <summary>Untrusted provider payload violated contract or size ceiling.</summary>
    SchemaOrContractMismatch = 5,

    /// <summary>Target URL or IP violated outbound egress/SSRF policy.</summary>
    EgressPolicyViolation = 6,

    /// <summary>Socket or DNS transport failure.</summary>
    NetworkError = 7,
}
