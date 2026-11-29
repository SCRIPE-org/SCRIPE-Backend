namespace Identity.Application.DTOs.Auth;

/// <summary>Credential allowed during authentication</summary>
public sealed record AllowCredential(string Id, string Type, IReadOnlyList<string>? Transports);
