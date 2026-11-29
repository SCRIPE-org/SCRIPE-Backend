using System.Security.Claims;

namespace Identity.Application.Abstractions;

/// <summary>
/// Outcome of validating an inbound SAML response at the Assertion Consumer Service.
/// </summary>
/// <remarks>
/// The server-side <see cref="ExternalAuthStateTicket"/> (RelayState) is consumed (single use) <em>before</em> the
/// signature is verified, so <see cref="Ticket"/> is populated even on failure whenever the RelayState was valid;
/// <see cref="FallbackOrigin"/> carries the provider's tenant (or platform) frontend origin so even an expired or replayed
/// RelayState sends the browser back to the right frontend host rather than the API host.
/// </remarks>
public sealed class SamlAssertionResult
{
    private SamlAssertionResult() { }

    /// <summary>Gets a value indicating whether the response was fully validated (signature, audience, issuer, state, InResponseTo).</summary>
    public bool Succeeded { get; private init; }

    /// <summary>Gets the machine-readable failure code (e.g. <c>saml_invalid_state</c>); <c>null</c> on success.</summary>
    public string? ErrorCode { get; private init; }

    /// <summary>Gets the validated principal built from the assertion; <c>null</c> on failure.</summary>
    public ClaimsPrincipal? Principal { get; private init; }

    /// <summary>Gets the consumed state ticket (purpose, link target, validated return origin) when the RelayState was valid.</summary>
    public ExternalAuthStateTicket? Ticket { get; private init; }

    /// <summary>Gets the resolved frontend origin for the identity provider (tenant frontend or platform frontend).</summary>
    public string? FallbackOrigin { get; private init; }

    /// <summary>Gets a value indicating whether the asserted AuthnContext proves multi-factor authentication.</summary>
    public bool MfaSatisfied { get; private init; }

    /// <summary>Gets the first <c>AuthnContextClassRef</c> found in the validated assertion, if any.</summary>
    public string? AuthnContextClassRef { get; private init; }

    /// <summary>Creates a successful result.</summary>
    public static SamlAssertionResult Success(
        ClaimsPrincipal principal,
        ExternalAuthStateTicket ticket,
        bool mfaSatisfied,
        string? authnContextClassRef,
        string? fallbackOrigin = null
    ) =>
        new()
        {
            Succeeded = true,
            Principal = principal,
            Ticket = ticket,
            MfaSatisfied = mfaSatisfied,
            AuthnContextClassRef = authnContextClassRef,
            FallbackOrigin = fallbackOrigin,
        };

    /// <summary>Creates a failed result carrying the consumed ticket and/or provider fallback origin when available.</summary>
    public static SamlAssertionResult Failure(
        string errorCode,
        ExternalAuthStateTicket? ticket = null,
        string? fallbackOrigin = null
    ) =>
        new()
        {
            Succeeded = false,
            ErrorCode = errorCode,
            Ticket = ticket,
            FallbackOrigin = fallbackOrigin,
        };
}
