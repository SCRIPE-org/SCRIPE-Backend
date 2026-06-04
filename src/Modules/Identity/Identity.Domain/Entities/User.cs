using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// User entity - PURE DATA CLASS.
/// </summary>
public class User : AggregateRoot<Guid>
{
    [MaxLength(100)]
    public string? FirstName { get; set; }

    [MaxLength(100)]
    public string? LastName { get; set; }

    [MaxLength(100)]
    public string? MiddleName { get; set; }

    public DateTime? BirthDate { get; set; }

    [MaxLength(100)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? NationalId { get; set; }

    public int? Gender { get; set; }

    [MaxLength(500)]
    public string? ImagePath { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(100)]
    public string? Government { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [Required]
    [MaxLength(100)]
    public string Username { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = null!;

    public int Providers { get; set; }

    public bool IsEmailVerified { get; set; }
    public bool IsPhoneVerified { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEnd { get; set; }

    public Guid TenantId { get; set; }

    // 2FA Fields
    [MaxLength(100)]
    public string? TwoFactorSecret { get; set; }
    public bool IsTwoFactorEnabled { get; set; }

    [MaxLength(2000)]
    public string? BackupCodesJson { get; set; }

    [MaxLength(100)]
    public string? LastTwoFactorCodeUsed { get; set; }
    public DateTime? LastTwoFactorCodeUsedAt { get; set; }

    /// <summary>
    /// Set to true when a DSR Restriction request is active for this user.
    /// Managed by IdentityUserDataRestrictor via DSR workflow.
    /// </summary>
    public bool IsProcessingRestricted { get; set; }

    public virtual Tenant Tenant { get; set; } = default!;
}
