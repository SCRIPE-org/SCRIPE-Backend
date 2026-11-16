namespace Identity.Application.Abstractions;

/// <summary>
/// Verified WebAuthn credential metadata returned by Fido2NetLib upon completing registration.
/// </summary>
/// <param name="CredentialId">Raw credential ID bytes.</param>
/// <param name="PublicKey">COSE-encoded credential public key bytes.</param>
/// <param name="SignCount">Initial authenticator signature counter.</param>
/// <param name="IsDiscoverable">Whether a discoverable/resident credential was requested/created.</param>
/// <param name="AaGuid">Authenticator Attestation GUID reported by Fido2NetLib.</param>
/// <param name="AttestationType">Attestation format/type reported by Fido2NetLib.</param>
/// <param name="DeviceType">Credential backup eligibility classification (<c>MultiDevice</c> or <c>SingleDevice</c>).</param>
/// <param name="IsBackedUp">Whether the credential is currently backed up.</param>
/// <param name="Transports">Verified transport identifiers reported by the authenticator or client.</param>
public sealed record PasskeyAttestationVerificationResult(
    byte[] CredentialId,
    byte[] PublicKey,
    uint SignCount,
    bool IsDiscoverable,
    Guid AaGuid,
    string AttestationType,
    string DeviceType,
    bool IsBackedUp,
    IReadOnlyList<string> Transports
);
