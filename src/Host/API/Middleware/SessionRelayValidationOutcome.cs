namespace API.Middleware;

/// <summary>
/// Result of verifying incoming <c>X-Scripe-Session-Relay-*</c> HMAC authentication headers
/// (<c>SEC-RELAY-01</c>).
/// </summary>
public sealed record SessionRelayValidationOutcome(
    bool IsRelayRequest,
    bool IsAuthenticated,
    int FailureStatusCode,
    string ErrorCode,
    string ErrorMessage
)
{
    /// <summary>Represents a normal non-relay HTTP request carrying no relay headers.</summary>
    public static SessionRelayValidationOutcome NotRelay() =>
        new(false, false, StatusCodes.Status200OK, string.Empty, string.Empty);

    /// <summary>Represents a verified, replay-checked first-party session relay call.</summary>
    public static SessionRelayValidationOutcome Authenticated() =>
        new(true, true, StatusCodes.Status200OK, string.Empty, string.Empty);

    /// <summary>Represents a failed or misconfigured session relay call that must fail closed.</summary>
    public static SessionRelayValidationOutcome Fail(
        int statusCode,
        string errorCode,
        string errorMessage
    ) => new(true, false, statusCode, errorCode, errorMessage);
}
