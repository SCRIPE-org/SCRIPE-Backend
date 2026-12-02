using System.Text.RegularExpressions;
using Marketplace.Application.Abstractions;

namespace Marketplace.Infrastructure.Services;

/// <summary>
/// Default implementation of <see cref="ISecurityScanService"/> that performs static
/// pattern analysis of plugin manifest JSON for known security threats.
///
/// Checks performed:
///   1. SQL injection patterns in string values
///   2. XSS / script injection vectors
///   3. Disallowed URL schemes (javascript:, data:, file:)
///   4. Excessive permissions requested (more than 10 distinct permission keys)
///   5. Overly broad wildcard permissions (**)
/// </summary>
public sealed partial class ManifestSecurityScanner : ISecurityScanService
{
    // --- Pattern definitions ---

    private static readonly Regex SqlInjectionPattern = MyRegex();

    private static readonly Regex XssPattern = MyRegex1();

    private static readonly Regex DisallowedSchemePattern = MyRegex2();

    private static readonly Regex WildcardPermissionPattern = MyRegex3();

    public Task<SecurityScanResult> ScanManifestAsync(
        string manifestJson,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(manifestJson))
            return Task.FromResult(SecurityScanResult.Clean);

        var violations = new List<string>();

        // Check 1: SQL injection patterns
        if (SqlInjectionPattern.IsMatch(manifestJson))
            violations.Add("Potential SQL injection pattern detected in manifest.");

        // Check 2: XSS patterns
        if (XssPattern.IsMatch(manifestJson))
            violations.Add("Potential XSS / script injection pattern detected in manifest.");

        // Check 3: Disallowed URL schemes
        if (DisallowedSchemePattern.IsMatch(manifestJson))
            violations.Add(
                "Disallowed URL scheme (javascript:, data:, file:) detected in manifest."
            );

        // Check 4: Wildcard permissions
        if (WildcardPermissionPattern.IsMatch(manifestJson))
            violations.Add("Overly broad wildcard permission (**) is not allowed in manifests.");

        // Check 5: Excessive permissions (basic count heuristic)
        var permissionMatches = MyRegex4().Matches(manifestJson);
        foreach (Match match in permissionMatches)
        {
            var permissionList = match.Groups[1].Value;
            var count = permissionList.Split(',').Length;
            if (count > 10)
                violations.Add(
                    $"Excessive permissions requested ({count}). Maximum allowed is 10."
                );
        }

        return Task.FromResult(
            violations.Count == 0
                ? SecurityScanResult.Clean
                : new SecurityScanResult(false, violations.ToArray())
        );
    }

    [GeneratedRegex(
        @"('|--|;|\/\*|\*\/|xp_|exec\s|execute\s|insert\s+into|drop\s+table|union\s+select|select\s+\*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex();

    [GeneratedRegex(
        @"(<\s*script|javascript\s*:|on\w+\s*=|<\s*iframe|<\s*img\s+.*src\s*=|eval\s*\(|document\.cookie|document\.write)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex1();

    [GeneratedRegex(
        @"(javascript:|data:text\/html|data:application|file:\/\/|vbscript:)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        "en-US"
    )]
    private static partial Regex MyRegex2();

    [GeneratedRegex(@"\*\*", RegexOptions.Compiled)]
    private static partial Regex MyRegex3();

    [GeneratedRegex(@"""permissions""\s*:\s*\[([^\]]+)\]", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex MyRegex4();
}
