namespace Identity.Application.DTOs.Auth;

/// <summary>Credential to exclude during registration (already registered)</summary>
public sealed record ExcludeCredential(string Id, string Type, IReadOnlyList<string>? Transports);
