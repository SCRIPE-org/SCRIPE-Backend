namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/registration/begin</summary>
public sealed record BeginPasskeyRegistrationRequest(string? DeviceName = null);
