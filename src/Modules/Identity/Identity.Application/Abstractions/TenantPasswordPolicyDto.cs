namespace Identity.Application.Abstractions;

/// <summary>
/// Effective password policy rules for a tenant.
/// </summary>
/// <param name="MinLength">Minimum required password length.</param>
/// <param name="RequireUppercase">Whether at least one uppercase letter is required.</param>
/// <param name="RequireNumber">Whether at least one numeric digit is required.</param>
/// <param name="RequireSpecial">Whether at least one special character is required.</param>
public sealed record TenantPasswordPolicyDto(
    int MinLength,
    bool RequireUppercase,
    bool RequireNumber,
    bool RequireSpecial
);
