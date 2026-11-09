using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Connected Enterprise SSO Identity Provider item in /account/integrations.
/// </summary>
public sealed record AccountSsoLinkDto(
    string ProviderId,
    string ProviderName,
    string ProtocolType,
    bool IsConnected,
    string? ExternalSubjectId,
    string? ExternalEmail,
    DateTime? ConnectedAtUtc
);

/// <summary>
/// Personal Access Token (PAT) item in /account/integrations.
/// </summary>
public sealed record AccountPersonalAccessTokenDto(
    string Id,
    string Name,
    string TokenPrefix,
    IReadOnlyList<string> Scopes,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    string? LastUsedIp
);

/// <summary>
/// Response DTO for Page 9: /account/integrations (Connected SSO & Personal Access Tokens).
/// </summary>
public sealed record AccountIntegrationsDto(
    IReadOnlyList<AccountSsoLinkDto> ConnectedSsoProviders,
    IReadOnlyList<AccountPersonalAccessTokenDto> PersonalAccessTokens,
    IReadOnlyList<string> AvailableScopes
);

/// <summary>
/// Request payload for POST /api/v1/account/integrations (Create PAT).
/// </summary>
public sealed record CreateAccountIntegrationItemRequest(
    [Required] [MaxLength(32)] string ItemType,
    [Required] [MaxLength(120)] string Name,
    IReadOnlyList<string>? Scopes = null,
    int ExpiresInDays = 90
);

/// <summary>
/// Result returned when creating a Personal Access Token (includes one-time plaintext secret).
/// </summary>
public sealed record CreatedAccountIntegrationItemResultDto(
    string Id,
    string ItemType,
    string Name,
    string PreviewOrFingerprint,
    string? OneTimePlaintextSecret,
    DateTime CreatedAtUtc
);
