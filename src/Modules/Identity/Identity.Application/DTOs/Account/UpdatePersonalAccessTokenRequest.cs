using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for <c>PUT /api/v1/account/integrations/pats/{patId}</c> to update
/// a Personal Access Token's metadata, least-privilege scopes, CIDR restrictions, or expiry window.
/// </summary>
/// <param name="Name">Updated friendly label for the token.</param>
/// <param name="Description">Optional operational purpose description.</param>
/// <param name="Scopes">Updated granted permission scopes constrained by caller authority.</param>
/// <param name="AllowedCidrs">Optional IPv4/IPv6 CIDR network perimeter restrictions.</param>
/// <param name="ExpiresInDays">Optional refreshed token lifetime in days (1 to 365).</param>
/// <param name="RowVersion">Optimistic concurrency version token guarding concurrent updates.</param>
public sealed record UpdatePersonalAccessTokenRequest(
    [Required] [MaxLength(120)] string Name,
    [MaxLength(500)] string? Description = null,
    IReadOnlyList<string>? Scopes = null,
    IReadOnlyList<string>? AllowedCidrs = null,
    int? ExpiresInDays = null,
    byte[]? RowVersion = null
);
