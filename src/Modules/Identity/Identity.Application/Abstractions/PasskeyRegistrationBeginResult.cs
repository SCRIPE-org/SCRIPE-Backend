namespace Identity.Application.Abstractions;

/// <summary>
/// Result produced when initiating a WebAuthn passkey registration ceremony via Fido2NetLib.
/// </summary>
/// <param name="Options">Client-facing <c>PublicKeyCredentialCreationOptions</c> payload.</param>
/// <param name="Challenge">Raw cryptographic challenge bytes.</param>
/// <param name="OptionsJson">Canonical serialized <c>CredentialCreateOptions</c> JSON for atomic challenge consumption.</param>
/// <param name="AttachmentMode">Server-resolved authenticator attachment mode (<c>platform</c>, <c>hybrid</c>, or <c>cross-platform</c>).</param>
/// <param name="ResolvedOrigin">Resolved WebAuthn origin bound to the ceremony.</param>
public sealed record PasskeyRegistrationBeginResult(
    RegistrationOptionsDto Options,
    byte[] Challenge,
    string OptionsJson,
    string AttachmentMode,
    string ResolvedOrigin
);
