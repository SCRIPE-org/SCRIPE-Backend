namespace Identity.Application.Abstractions;

/// <summary>
/// Result produced when initiating a WebAuthn passkey authentication/sudo assertion ceremony.
/// </summary>
/// <param name="Options">Client-facing assertion options payload.</param>
/// <param name="Challenge">Raw cryptographic challenge bytes.</param>
/// <param name="OptionsJson">Canonical serialized <c>AssertionOptions</c> JSON for atomic challenge consumption.</param>
/// <param name="ResolvedOrigin">Resolved WebAuthn origin bound to the ceremony.</param>
public sealed record PasskeyAuthenticationBeginResult(
    AuthenticationOptionsDto Options,
    byte[] Challenge,
    string OptionsJson,
    string ResolvedOrigin
);
