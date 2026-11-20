namespace Identity.Application.DTOs.Account;

/// <summary>
/// Result returned when creating a Personal Access Token (includes one-time plaintext secret).
/// </summary>
/// <param name="Id">Unique identifier of the created token.</param>
/// <param name="ItemType">Integration item type (<c>PAT</c>).</param>
/// <param name="Name">Label assigned to the token.</param>
/// <param name="PreviewOrFingerprint">Masked token prefix or fingerprint.</param>
/// <param name="OneTimePlaintextSecret">One-time plaintext secret shown immediately upon creation only.</param>
/// <param name="CreatedAtUtc">UTC creation timestamp.</param>
public sealed record CreatedAccountIntegrationItemResultDto(
    string Id,
    string ItemType,
    string Name,
    string PreviewOrFingerprint,
    string? OneTimePlaintextSecret,
    DateTime CreatedAtUtc
);
