namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/authentication/begin</summary>
public sealed record BeginPasskeyAuthenticationRequest(string? Identifier, string? TenantId);
