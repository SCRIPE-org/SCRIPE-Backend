namespace Identity.Application.Abstractions;

/// <summary>
/// Verified assertion output returned by Fido2NetLib upon authenticating a WebAuthn passkey.
/// </summary>
/// <param name="CredentialId">Verified credential ID bytes.</param>
/// <param name="NewSignCount">Updated monotonic signature counter reported by the authenticator.</param>
/// <param name="UserHandle">Optional WebAuthn <c>userHandle</c> bytes returned by discoverable credentials.</param>
/// <param name="IsBackedUp">Updated backup flag from authenticator data flags.</param>
/// <param name="UserVerified">Whether the authenticator proved WebAuthn User Verification (UV) + User Presence (UP).</param>
public sealed record PasskeyAssertionVerificationResult(
    byte[] CredentialId,
    uint NewSignCount,
    byte[]? UserHandle,
    bool IsBackedUp,
    bool UserVerified = true
);
