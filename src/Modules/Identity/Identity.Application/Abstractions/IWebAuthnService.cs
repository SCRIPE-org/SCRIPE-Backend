using Identity.Application.DTOs.Auth;

namespace Identity.Application.Abstractions;

/// <summary>
/// Abstraction over WebAuthn/FIDO2 cryptographic operations.
/// Hides the concrete Fido2NetLib implementation from the Application layer.
/// </summary>
public interface IWebAuthnService
{
    /// <summary>
    /// Begin a registration ceremony — generate PublicKeyCredentialCreationOptions.
    /// </summary>
    /// <param name="adminId">ID of the admin registering a new passkey</param>
    /// <param name="userName">Admin's username (used as credential user name)</param>
    /// <param name="displayName">Admin's display name (shown by authenticator)</param>
    /// <param name="existingCredentialIds">IDs of already-registered credentials to exclude</param>
    /// <returns>Registration options DTO and raw challenge bytes</returns>
    Task<(RegistrationOptionsDto Options, byte[] Challenge)> BeginRegistrationAsync(
        Guid adminId,
        string userName,
        string displayName,
        IReadOnlyList<byte[]> existingCredentialIds);

    /// <summary>
    /// Complete a registration ceremony — verify attestation and extract credential data.
    /// </summary>
    /// <param name="challenge">Original challenge bytes</param>
    /// <param name="attestationObjectBase64">Base64-encoded attestation object from authenticator</param>
    /// <param name="clientDataJsonBase64">Base64-encoded client data JSON</param>
    /// <returns>Credential ID, public key, sign count, and discoverability flag</returns>
    Task<(byte[] CredentialId, byte[] PublicKey, uint SignCount, bool IsDiscoverable)>
        CompleteRegistrationAsync(
            byte[] challenge,
            string attestationObjectBase64,
            string clientDataJsonBase64
        );

    /// <summary>
    /// Begin an authentication ceremony — generate PublicKeyCredentialRequestOptions.
    /// </summary>
    /// <param name="allowedCredentials">
    /// Credentials to allow during authentication.
    /// Null for discoverable credential flow (no identifier provided).
    /// </param>
    /// <returns>Authentication options DTO and raw challenge bytes</returns>
    Task<(AuthenticationOptionsDto Options, byte[] Challenge)> BeginAuthenticationAsync(
        IReadOnlyList<(byte[] CredentialId, string? Transports)>? allowedCredentials);

    /// <summary>
    /// Verify an authentication assertion — validate the signature and update sign count.
    /// </summary>
    /// <param name="challenge">Original challenge bytes</param>
    /// <param name="credentialId">The credential ID from the assertion</param>
    /// <param name="publicKey">Stored public key for this credential</param>
    /// <param name="storedSignCount">Previously stored signature counter</param>
    /// <param name="authenticatorDataBase64">Base64 authenticator data from the assertion</param>
    /// <param name="clientDataJsonBase64">Base64 client data JSON from the assertion</param>
    /// <param name="signatureBase64">Base64 assertion signature</param>
    /// <returns>Verified credential ID, new sign count, and optional user handle</returns>
    Task<(byte[] CredentialId, uint NewSignCount, byte[]? UserHandle)>
        VerifyAssertionAsync(
            byte[] challenge,
            byte[] credentialId,
            byte[] publicKey,
            uint storedSignCount,
            string authenticatorDataBase64,
            string clientDataJsonBase64,
            string signatureBase64
        );
}

/// <summary>
/// Registration options returned by IWebAuthnService.BeginRegistrationAsync.
/// Lightweight DTO — avoids leaking Fido2NetLib types into Application layer.
/// </summary>
public sealed record RegistrationOptionsDto(
    string RpId,
    string RpName,
    IReadOnlyList<PublicKeyCredentialParam> PubKeyCredParams,
    int Timeout,
    string Attestation,
    AuthenticatorSelection AuthenticatorSelection
);

/// <summary>
/// Authentication options returned by IWebAuthnService.BeginAuthenticationAsync.
/// </summary>
public sealed record AuthenticationOptionsDto(
    string RpId,
    int Timeout,
    string UserVerification
);

