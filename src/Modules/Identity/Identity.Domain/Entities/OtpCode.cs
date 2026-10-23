using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// OtpCode entity - PURE DATA CLASS.
/// </summary>
public class OtpCode : AuditableEntity<Guid>
{
    public Guid? UserId { get; set; }
    public Guid? AdminId { get; set; }

    [Required]
    [AuditRedacted]
    [MaxLength(10)]
    public string Code { get; set; } = null!;

    public int Purpose { get; set; }

    public DateTime ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 5;
    public bool IsUsed { get; set; }

    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string Email { get; set; } = null!;

    public void Invalidate()
    {
        IsUsed = true;
    }

    // Navigation
    public virtual User? User { get; set; }
    public virtual Admin? Admin { get; set; }
}
