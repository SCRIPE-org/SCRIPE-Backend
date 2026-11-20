namespace Identity.Application.Abstractions;

/// <summary>
/// Classifies SAML <c>AuthnContextClassRef</c> URIs asserted by an external Identity Provider so the
/// hybrid-MFA policy can decide whether the IdP already performed multi-factor authentication.
/// </summary>
public static class SamlAuthnContextClassifier
{
    /// <summary>
    /// Authentication-context class names (last URN segment) that prove a second factor or a
    /// hardware/cryptographic credential.
    /// </summary>
    private static readonly HashSet<string> MfaClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "MobileTwoFactorContract",
        "MobileTwoFactorUnregistered",
        "TimeSyncToken",
        "SmartcardPKI",
        "Smartcard",
        "X509",
        "PGP",
        "TLSClient",
    };

    /// <summary>Case-insensitive fragments that mark a class reference as multi-factor.</summary>
    private static readonly string[] MfaFragments =
    [
        "mfa",
        "multifactor",
        "twofactor",
        "otp",
        "fido",
        "hwk",
        "swk",
    ];

    /// <summary>
    /// Returns <c>true</c> when the single <paramref name="classRef"/> denotes multi-factor authentication.
    /// <c>Kerberos</c> (and every password-only class) is never treated as MFA.
    /// </summary>
    public static bool IsMultiFactor(string? classRef)
    {
        if (string.IsNullOrWhiteSpace(classRef))
            return false;

        var value = classRef.Trim();
        var lastSegment = value[(value.LastIndexOfAny([':', '/', '#']) + 1)..];

        if (
            string.Equals(lastSegment, "Kerberos", StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                lastSegment,
                "IntegratedWindowsAuthentication",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return false;
        }

        if (MfaClassNames.Contains(lastSegment))
            return true;

        foreach (var fragment in MfaFragments)
        {
            if (value.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns <c>true</c> when at least one of the asserted class references denotes multi-factor authentication.
    /// </summary>
    public static bool IsMultiFactor(IEnumerable<string?>? classRefs) =>
        classRefs is not null && classRefs.Any(IsMultiFactor);
}
