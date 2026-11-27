namespace Identity.Application.Abstractions;

/// <summary>
/// Abstraction over WebAuthn/FIDO2 cryptographic operations backed by <c>Fido2NetLib</c>.
/// Hides Fido2NetLib types from the Application layer while supporting full ceremony options,
/// attachment modes, origin/RP validation, UV checks, AAGUID extraction, and backup flags.
/// </summary>
public interface IWebAuthnService
{
    /// <summary>
    /// Configured lifetime of issued WebAuthn challenges (defaults to 300 seconds / 5 minutes).
    /// </summary>
    TimeSpan ChallengeTtl => TimeSpan.FromMinutes(5);

    /// <summary>
    /// Begin a registration ceremony using default attachment policy.
    /// </summary>
    /// <param name="adminId">Unique identifier of the admin registering a credential.</param>
    /// <param name="userName">Account username or email passed as the WebAuthn user name.</param>
    /// <param name="displayName">Human-readable WebAuthn display name.</param>
    /// <param name="existingCredentialIds">Credential identifiers already registered to exclude from re-registration.</param>
    /// <returns>The client registration options DTO and the generated challenge bytes.</returns>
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
    /// <param name="adminId">Unique identifier of the admin registering a credential.</param>
    /// <param name="userName">Account username or email passed as the WebAuthn user name.</param>
    /// <param name="displayName">Human-readable WebAuthn display name.</param>
    /// <param name="existingCredentialIds">Credential identifiers already registered to exclude from re-registration.</param>
    /// <param name="mode">Optional authenticator attachment mode (<c>platform</c>, <c>hybrid</c>, or <c>cross-platform</c>).</param>
    /// <param name="origin">Optional explicit ceremony origin override; falls back to validated HTTP request headers when omitted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Structured begin result with client options, raw challenge, serialized options JSON, canonical mode, and resolved origin.</returns>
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
    /// <param name="challenge">Raw challenge bytes previously issued to the client.</param>
    /// <param name="attestationObjectBase64">Base64url-encoded authenticator attestation object.</param>
    /// <param name="clientDataJsonBase64">Base64url-encoded WebAuthn clientDataJSON payload.</param>
    /// <returns>Verified credential ID, COSE public key bytes, initial signature counter, and discoverable credential flag.</returns>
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
    /// <param name="optionsJson">Server-stored serialized <c>CredentialCreateOptions</c> JSON.</param>
    /// <param name="credentialId">Optional client-reported raw credential ID; extracted from attestation authData when null.</param>
    /// <param name="attestationObjectBase64">Base64url-encoded authenticator attestation object.</param>
    /// <param name="clientDataJsonBase64">Base64url-encoded WebAuthn clientDataJSON payload.</param>
    /// <param name="clientTransports">Optional authenticator transports reported by the browser credential API.</param>
    /// <param name="isCredentialUnique">Optional asynchronous uniqueness callback confirming the credential ID is unused.</param>
    /// <param name="expectedOrigin">Optional server-bound expected ceremony origin from challenge creation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Full verified passkey attestation metadata including public key, AAGUID, device type, backup flag, and transports.</returns>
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
    /// <param name="allowedCredentials">Optional credential descriptors restricting eligible authenticators; <see langword="null"/> for discoverable login.</param>
    /// <returns>The client assertion options DTO and generated challenge bytes.</returns>
    Task<(AuthenticationOptionsDto Options, byte[] Challenge)> BeginAuthenticationAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials
    );

    /// <summary>
    /// Begin an authentication or biometric sudo assertion ceremony, returning serialized
    /// <c>AssertionOptions</c> JSON bound to allowed credentials and resolved origin.
    /// </summary>
    /// <param name="allowedCredentials">Optional credential descriptors restricting eligible authenticators; <see langword="null"/> for discoverable login.</param>
    /// <param name="origin">Optional explicit ceremony origin override; falls back to validated HTTP request headers when omitted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Structured begin result containing client options, raw challenge, serialized options JSON, and resolved origin.</returns>
    Task<PasskeyAuthenticationBeginResult> BeginAuthenticationWithOptionsAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials,
        string? origin = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verify an authentication assertion using reconstructed options bound to the challenge bytes.
    /// </summary>
    /// <param name="challenge">Raw challenge bytes previously issued to the client.</param>
    /// <param name="credentialId">Raw credential identifier asserted by the authenticator.</param>
    /// <param name="publicKey">Stored COSE public key bytes for signature verification.</param>
    /// <param name="storedSignCount">Last persisted signature counter used for clone detection.</param>
    /// <param name="authenticatorDataBase64">Base64url-encoded WebAuthn authenticatorData bytes.</param>
    /// <param name="clientDataJsonBase64">Base64url-encoded WebAuthn clientDataJSON payload.</param>
    /// <param name="signatureBase64">Base64url-encoded assertion signature.</param>
    /// <returns>Verified credential ID, updated signature counter, and optional user handle bytes.</returns>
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
    /// <param name="optionsJson">Server-stored serialized <c>AssertionOptions</c> JSON.</param>
    /// <param name="credentialId">Raw credential identifier asserted by the authenticator.</param>
    /// <param name="publicKey">Stored COSE public key bytes for signature verification.</param>
    /// <param name="storedSignCount">Last persisted signature counter used for clone detection.</param>
    /// <param name="authenticatorDataBase64">Base64url-encoded WebAuthn authenticatorData bytes.</param>
    /// <param name="clientDataJsonBase64">Base64url-encoded WebAuthn clientDataJSON payload.</param>
    /// <param name="signatureBase64">Base64url-encoded assertion signature.</param>
    /// <param name="userHandle">Optional WebAuthn <c>userHandle</c> returned by discoverable credentials.</param>
    /// <param name="isUserHandleOwner">Optional callback verifying credential ownership against the asserted user handle.</param>
    /// <param name="expectedOrigin">Optional server-bound expected ceremony origin from challenge creation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Verified assertion result including credential ID, updated signature counter, user handle, and backup flag.</returns>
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

    /// <summary>
    /// Validates that <paramref name="resolvedOrigin"/> (configured allowlist, verified active
    /// custom domain, or workspace subdomain) is permitted for <paramref name="expectedTenantId"/>.
    /// </summary>
    Task ValidateCeremonyOriginForTenantAsync(
        string resolvedOrigin,
        Guid? expectedTenantId,
        CancellationToken ct = default
    ) => Task.CompletedTask;
}
