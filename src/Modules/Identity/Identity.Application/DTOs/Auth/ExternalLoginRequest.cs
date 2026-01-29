using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request for external OAuth provider login.
/// </summary>
public sealed record ExternalLoginRequest([Required] string Token, string? DeviceInfo);
