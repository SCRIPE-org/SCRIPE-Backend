namespace Identity.Application.Abstractions;

/// <summary>
/// Effective password policy rules for a tenant.
/// </summary>
/// <param name="MinLength">Minimum required password length.</param>
/// <param name="RequireUppercase">Whether at least one uppercase letter is required.</param>
/// <param name="RequireNumber">Whether at least one numeric digit is required.</param>
/// <param name="RequireSpecial">Whether at least one special character is required.</param>
/// <param name="RequireLowercase">Whether at least one lowercase letter is required.</param>
/// <param name="MaxLength">Maximum permitted password length (128).</param>
/// <param name="HistoryCount">Number of prior passwords blocked from immediate reuse.</param>
/// <param name="CheckBreachedPasswords">Whether common/breached password denylist screening is active.</param>
/// <param name="ExpiryDays">Days until password expiry, or null when non-expiring.</param>
public sealed record TenantPasswordPolicyDto(
    int MinLength,
    bool RequireUppercase,
    bool RequireNumber,
    bool RequireSpecial,
    bool RequireLowercase = false,
    int MaxLength = 128,
    int HistoryCount = 5,
    bool CheckBreachedPasswords = true,
    int? ExpiryDays = null
)
{
    /// <summary>Converts this validator DTO into the standardized API <see cref="PasswordPolicyDto"/>.</summary>
    public PasswordPolicyDto ToPasswordPolicyDto() =>
        new(
            MinLength,
            MaxLength,
            RequireUppercase,
            RequireLowercase,
            RequireNumber,
            RequireSpecial,
            ExpiryDays,
            HistoryCount,
            CheckBreachedPasswords
        );
}
