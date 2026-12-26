namespace Identity.Application.Commands.Auth;

/// <summary>
/// Summary of an external identity provider login linked to an User or CustomerAccount.
/// </summary>
public sealed record ExternalLoginItemDto(
    Guid Id,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName,
    DateTime LinkedAt,
    DateTime? LastUsedAt
);
