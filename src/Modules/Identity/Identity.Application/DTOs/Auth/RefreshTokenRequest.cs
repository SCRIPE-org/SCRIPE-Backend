using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for refreshing access token
/// </summary>
public sealed record RefreshTokenRequest([Required] string RefreshToken);
