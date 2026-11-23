using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /passkeys/registration/begin</summary>
/// <param name="DeviceName">Optional friendly device label.</param>
/// <param name="Mode">Optional authenticator attachment mode: platform, hybrid, or cross-platform.</param>
public sealed record BeginPasskeyRegistrationRequest(
    [property: MaxLength(200)] string? DeviceName = null,
    string? Mode = null
);
