namespace Identity.Application.DTOs.Account;

/// <summary>
/// Personal Access Token (PAT) item in /account/integrations.
/// </summary>
/// <param name="Id">Unique identifier of the token record.</param>
/// <param name="Name">Human-readable label assigned to the token.</param>
/// <param name="TokenPrefix">Non-secret masked token prefix for identification.</param>
/// <param name="Scopes">Authorization scopes granted to the token.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the token was issued.</param>
/// <param name="ExpiresAtUtc">UTC timestamp when the token expires.</param>
/// <param name="LastUsedAtUtc">UTC timestamp when the token was last used.</param>
/// <param name="LastUsedIp">Source IP address from the token's last use.</param>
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
