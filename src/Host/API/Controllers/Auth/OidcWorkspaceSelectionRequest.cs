namespace API.Controllers;

/// <summary>
/// Request DTO for completing workspace selection during OIDC SSO login.
/// </summary>
public sealed record OidcWorkspaceSelectionRequest(string Token, string TenantId);
