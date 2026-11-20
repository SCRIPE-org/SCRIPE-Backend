using AstraFlow.Security;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Cached WebAuthn challenge representation for low-latency zero-padding mismatch handshakes.
/// </summary>
public sealed record CachedWebAuthnChallenge(
    Guid? AdminId,
    [property: AstraSensitive] byte[] ChallengeBytes,
    string CeremonyType,
    DateTime ExpiresAt,
    Guid? ChallengeId = null,
    string? OptionsJson = null,
    string? Origin = null,
    string? AttachmentMode = null,
    string? ChallengeToken = null
);
