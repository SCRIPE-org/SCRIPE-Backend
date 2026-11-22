namespace Identity.Application.DTOs.Auth;

/// <summary>
/// W3C WebAuthn User entity.
/// </summary>
public sealed record PasskeyUserEntity(string Id, string Name, string DisplayName);
