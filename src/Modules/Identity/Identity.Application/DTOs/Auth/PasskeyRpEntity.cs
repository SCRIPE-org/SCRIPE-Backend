namespace Identity.Application.DTOs.Auth;

/// <summary>
/// W3C WebAuthn Relying Party entity.
/// </summary>
public sealed record PasskeyRpEntity(string Name, string? Id = null);
