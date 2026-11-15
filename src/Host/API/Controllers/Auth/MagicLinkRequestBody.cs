namespace API.Controllers;

/// <summary>
/// Request DTO for requesting a passwordless magic-link email.
/// </summary>
public sealed record MagicLinkRequestBody(string Email, string? TenantId = null);
