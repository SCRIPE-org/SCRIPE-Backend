using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// OtpCode entity - PURE DATA CLASS.
/// </summary>
public class OtpCode : AuditableEntity<Guid>
{
    /// <summary>Identifier of the user associated with this OTP code, if user-scoped.</summary>
    public Guid? CustomerAccountId { get; set; }

    /// <summary>Identifier of the administrator associated with this OTP code, if admin-scoped.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors associated Admin/CustomerAccount TenantId; null for platform-level/pre-tenant flows) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Generated one-time passcode value or hash.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(10)]
    public string Code { get; set; } = null!;

    /// <summary>Numeric purpose discriminator identifying the verification flow.</summary>
    public int Purpose { get; set; }

    /// <summary>UTC timestamp when the OTP code expires.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Number of verification attempts recorded against this code.</summary>
    public int Attempts { get; set; }

    /// <summary>Maximum permitted verification attempts before lockout.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Whether the OTP code has been consumed or invalidated.</summary>
    public bool IsUsed { get; set; }

    /// <summary>Normalized recipient email address associated with this challenge.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string Email { get; set; } = null!;

    /// <summary>Marks this OTP code as used so it cannot be validated again.</summary>
    public void Invalidate()
    {
        IsUsed = true;
    }

    // Navigation
    /// <summary>Navigation property to the associated end user, if any.</summary>
    public virtual CustomerAccount? CustomerAccount { get; set; }

    /// <summary>Navigation property to the associated administrator, if any.</summary>
    public virtual global::Identity.Domain.Entities.User? User { get; set; }
}
