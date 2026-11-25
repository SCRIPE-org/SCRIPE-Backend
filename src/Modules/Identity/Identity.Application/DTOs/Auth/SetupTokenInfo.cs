using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Info returned when a setup token is validated.
/// </summary>
public sealed record SetupTokenInfo(
    string AdminUsername,
    string TenantName,
    string Email,
    bool IsValid,
    string? ErrorMessage = null,
    int? PasswordMinLength = null,
    bool? PasswordRequireUppercase = null,
    bool? PasswordRequireNumber = null,
    bool? PasswordRequireSpecial = null,
    string? AdminId = null,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    string? TenantId = null,
    PasswordPolicyDto? PasswordPolicy = null
);
