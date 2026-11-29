using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

/// <summary>
/// User information extracted from external provider.
/// </summary>
public sealed record ExternalUserInfo(
    string ProviderId,
    AuthProvider Provider,
    string? Email,
    bool EmailVerified,
    string? FirstName,
    string? LastName,
    string? ImageUrl
);
