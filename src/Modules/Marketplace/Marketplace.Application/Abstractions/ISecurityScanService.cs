namespace Marketplace.Application.Abstractions;

/// <summary>
/// Contract for scanning plugin manifest JSON payloads for security threats
/// before a submission is accepted for marketplace review.
/// </summary>
public interface ISecurityScanService
{
    /// <summary>
    /// Scans the provided manifest JSON for known security violations
    /// such as SQL injection patterns, XSS vectors, disallowed URL schemes,
    /// and excessive permission requests.
    /// </summary>
    /// <param name="manifestJson">Raw manifest JSON string to scan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="SecurityScanResult"/> with scan outcome and any violations found.</returns>
    Task<SecurityScanResult> ScanManifestAsync(string manifestJson, CancellationToken ct = default);
}

/// <summary>
/// The result of a security scan operation.
/// </summary>
/// <param name="IsSafe">True if no violations were found.</param>
/// <param name="Violations">List of violation descriptions if any threats were detected.</param>
/// <summary>
/// Represents the SecurityScanResult type.
/// </summary>
public record SecurityScanResult(bool IsSafe, string[] Violations)
{
    /// <summary>A clean scan result with no violations.</summary>
    public static SecurityScanResult Clean => new(true, []);
}
