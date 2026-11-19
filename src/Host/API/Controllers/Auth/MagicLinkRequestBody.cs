namespace API.Controllers;

/// <summary>
/// Request DTO for requesting a passwordless magic-link email.
/// </summary>
/// <param name="Email">Administrator email address.</param>
/// <param name="TenantId">Optional encrypted tenant identifier; empty/null means platform / multi-workspace discovery.</param>
public sealed record MagicLinkRequestBody(string Email, string? TenantId = null);
