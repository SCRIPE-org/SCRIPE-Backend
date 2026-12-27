namespace API.Controllers;

/// <summary>
/// Request DTO for linking an external identity provider account to a user.
/// </summary>
public sealed record LinkExternalAccountRequest(
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName
);
