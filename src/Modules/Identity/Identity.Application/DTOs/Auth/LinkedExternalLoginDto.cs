namespace Identity.Application.Commands.Auth;

/// <summary>
/// Response returned when an external identity provider account is linked.
/// </summary>
public sealed record LinkedExternalLoginDto(Guid Id, string ProviderName, string? Email);
