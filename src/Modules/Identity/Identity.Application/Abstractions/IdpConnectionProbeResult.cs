namespace Identity.Application.Abstractions;

/// <summary>
/// Outcome of an <see cref="IIdpConnectionProbe"/> request.
/// </summary>
/// <param name="Reached">True when an HTTP response was received from the remote host.</param>
/// <param name="StatusCode">HTTP status code (0 when <see cref="Reached"/> is false).</param>
/// <param name="Body">Response body, truncated to a safe maximum (null when not read).</param>
/// <param name="Error">Sanitised failure reason when <see cref="Reached"/> is false.</param>
public sealed record IdpConnectionProbeResult(
    bool Reached,
    int StatusCode,
    string? Body,
    string? Error
)
{
    /// <summary>True for a 2xx response.</summary>
    public bool IsSuccessStatus => Reached && StatusCode is >= 200 and < 300;

    /// <summary>Creates a failed (unreached) result.</summary>
    public static IdpConnectionProbeResult Failed(string error) => new(false, 0, null, error);
}
