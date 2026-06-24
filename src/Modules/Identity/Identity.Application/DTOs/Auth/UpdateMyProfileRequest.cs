using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Request DTO for admin updating their own profile
/// </summary>
public sealed record UpdateMyProfileRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [Phone][MaxLength(20)] string? PhoneNumber
)
{ public byte[]? RowVersion { get; set; } }
