namespace Identity.Application.Abstractions;

/// <summary>
/// SSRF-hardened outbound HTTP probe used by the identity-provider "Test connection" feature.
/// Implementations MUST require HTTPS, refuse credentials in the URL, refuse to follow redirects and
/// reject connections to loopback / private / link-local / cloud-metadata addresses (validated at
/// connect time so DNS-rebinding cannot bypass the check) unless local-development networking has
/// been explicitly enabled.
/// </summary>
public interface IIdpConnectionProbe
{
    /// <summary>
    /// Issues a bounded HTTP GET against an administrator-supplied URL.
    /// </summary>
    /// <param name="url">Absolute URL to probe.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The probe outcome; never throws for network or policy failures.</returns>
    Task<IdpConnectionProbeResult> GetAsync(string url, CancellationToken ct = default);
}
