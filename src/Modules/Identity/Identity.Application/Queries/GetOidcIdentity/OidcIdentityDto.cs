namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Defines utility methods and parameters for the Oidc Identity Dto component within the identity, billing, or system layers.
/// </summary>
public record OidcIdentityDto(Guid Id, string Username, bool IsOperationalUser, Guid? TenantId);
