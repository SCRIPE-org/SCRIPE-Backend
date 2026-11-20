namespace Identity.Application.Abstractions;

/// <summary>
/// Abstraction over WebAuthn/FIDO2 cryptographic operations backed by <c>Fido2NetLib</c>.
/// Hides Fido2NetLib types from the Application layer while supporting full ceremony options,
/// attachment modes, origin/RP validation, UV checks, AAGUID extraction, and backup flags.
/// </summary>
public interface IWebAuthnService
{
    /// <summary>
    /// Begin a registration ceremony using default attachment policy.
    /// </summary>
    Task<(RegistrationOptionsDto Options, byte[] Challenge)> BeginRegistrationAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds
    );

    /// <summary>
    /// Begin a registration ceremony with an explicit attachment mode
    /// (<c>platform</c>, <c>hybrid</c>, or <c>cross-platform</c>) and origin binding,
    /// returning serialized <c>CredentialCreateOptions</c> JSON for atomic replay-safe verification.
    /// </summary>
    Task<PasskeyRegistrationBeginResult> BeginRegistrationWithModeAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds,
        string? mode = null,
        string? origin = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Complete a registration ceremony from stored challenge bytes.
    /// </summary>
    Task<(
        byte[] CredentialId,
        byte[] PublicKey,
        uint SignCount,
        bool IsDiscoverable
    )> CompleteRegistrationAsync(
        byte[] challenge,
        string attestationObjectBase64,
        string clientDataJsonBase64
    );

    /// <summary>
    /// Complete a registration ceremony against the exact server-stored <c>CredentialCreateOptions</c> JSON
    /// using <c>Fido2NetLib</c> and return full credential metadata (AAGUID, DeviceType, IsBackedUp, Transports).
    /// </summary>
    Task<PasskeyAttestationVerificationResult> CompleteRegistrationWithOptionsAsync(
        string optionsJson,
        byte[]? credentialId,
        string attestationObjectBase64,
        string clientDataJsonBase64,
        IReadOnlyList<string>? clientTransports = null,
        Func<byte[], CancellationToken, Task<bool>>? isCredentialUnique = null,
        string? expectedOrigin = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Begin an authentication ceremony using default request context.
    /// </summary>
    Task<(AuthenticationOptionsDto Options, byte[] Challenge)> BeginAuthenticationAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials
    );

    /// <summary>
    /// Begin an authentication or biometric sudo assertion ceremony, returning serialized
    /// <c>AssertionOptions</c> JSON bound to allowed credentials and resolved origin.
    /// </summary>
    Task<PasskeyAuthenticationBeginResult> BeginAuthenticationWithOptionsAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials,
        string? origin = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verify an authentication assertion using reconstructed options bound to the challenge bytes.
    /// </summary>
    Task<(byte[] CredentialId, uint NewSignCount, byte[]? UserHandle)> VerifyAssertionAsync(
        byte[] challenge,
        byte[] credentialId,
        byte[] publicKey,
        uint storedSignCount,
        string authenticatorDataBase64,
        string clientDataJsonBase64,
        string signatureBase64
    );

    /// <summary>
    /// Verify an authentication or biometric sudo assertion against exact server-stored
    /// <c>AssertionOptions</c> JSON via <c>Fido2NetLib</c>, enforcing origin, RP ID, UV flag,
    /// credential ownership, signature, and clone/signature-counter checks.
    /// </summary>
    Task<PasskeyAssertionVerificationResult> VerifyAssertionWithOptionsAsync(
        string optionsJson,
        byte[] credentialId,
        byte[] publicKey,
        uint storedSignCount,
        string authenticatorDataBase64,
        string clientDataJsonBase64,
        string signatureBase64,
        byte[]? userHandle = null,
        Func<byte[], byte[], CancellationToken, Task<bool>>? isUserHandleOwner = null,
        string? expectedOrigin = null,
        CancellationToken ct = default
    );
}
