namespace Identity.Application.Abstractions;

/// <summary>
/// Standardized effective password policy exposed across public branding, recovery verification,
/// account setup validation, and authenticated password-policy endpoints.
/// </summary>
/// <param name="MinLength">Minimum permitted password length.</param>
/// <param name="MaxLength">Maximum permitted password length (128).</param>
/// <param name="RequireUppercase">Whether at least one uppercase letter is required.</param>
/// <param name="RequireLowercase">Whether at least one lowercase letter is required.</param>
/// <param name="RequireDigit">Whether at least one numeric digit is required.</param>
/// <param name="RequireSpecial">Whether at least one special character is required.</param>
/// <param name="ExpiryDays">Number of days until password expiry, or null when non-expiring.</param>
/// <param name="HistoryCount">Number of prior passwords blocked from immediate reuse.</param>
/// <param name="CheckBreachedPasswords">Whether common/breached password screening is enforced.</param>
public sealed record PasswordPolicyDto(
    int MinLength,
    int MaxLength,
    bool RequireUppercase,
    bool RequireLowercase,
    bool RequireDigit,
    bool RequireSpecial,
    int? ExpiryDays,
    int HistoryCount,
    bool CheckBreachedPasswords
);
