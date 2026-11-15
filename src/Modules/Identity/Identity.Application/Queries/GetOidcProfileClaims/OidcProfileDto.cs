namespace Identity.Application.Queries.GetOidcProfileClaims;

/// <summary>
/// Defines utility methods and parameters for the Oidc Profile Dto component within the identity, billing, or system layers.
/// </summary>
public record OidcProfileDto(
    string? Email,
    string? FirstName,
    string? LastName,
    string? Picture,
    string? PhoneNumber,
    bool IsEmailVerified
);
