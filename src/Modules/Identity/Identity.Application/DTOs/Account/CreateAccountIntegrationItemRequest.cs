using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for POST /api/v1/account/integrations (Create PAT).
/// </summary>
/// <param name="ItemType">Integration item type (<c>PAT</c>).</param>
/// <param name="Name">Human-readable name for the integration item.</param>
/// <param name="Scopes">Optional list of granted scopes.</param>
/// <param name="ExpiresInDays">Requested token lifetime in days.</param>
public sealed record CreateAccountIntegrationItemRequest(
    [Required] [MaxLength(32)] string ItemType,
    [Required] [MaxLength(120)] string Name,
    IReadOnlyList<string>? Scopes = null,
    int ExpiresInDays = 90
);
