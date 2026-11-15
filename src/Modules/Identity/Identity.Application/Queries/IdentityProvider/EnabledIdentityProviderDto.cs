namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Defines utility methods and parameters for the Enabled Identity Provider Dto component within the identity, billing, or system layers.
/// </summary>
public sealed record EnabledIdentityProviderDto(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder
);
