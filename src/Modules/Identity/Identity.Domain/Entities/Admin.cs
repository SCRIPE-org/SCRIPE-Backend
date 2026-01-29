using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Admin entity - PURE DATA CLASS.
/// All behavior handled by services/command handlers.
/// </summary>
public class Admin : AggregateRoot<Guid>
{
    [MaxLength(100)]
    public string? FirstName { get; set; }

    [MaxLength(100)]
    public string? LastName { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    public DateTime? LastLoginAt { get; set; }

    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEnd { get; set; }

    // 2FA/MFA Fields
    public bool IsTwoFactorEnabled { get; set; }

    [MaxLength(100)]
    public string? TwoFactorSecret { get; set; }

    /// <summary>
    /// JSON-serialized list of hashed backup codes
    /// </summary>
    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    /// <summary>
    /// Hashed last used 2FA code to prevent replay attacks
    /// </summary>
    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }

    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    // Navigation
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
}
