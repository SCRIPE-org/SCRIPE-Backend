using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Records a previously used salted password hash for a principal so password history
/// reuse checks can verify candidate passwords against the configured retention window.
/// </summary>
public class PasswordHistory : AuditableEntity<Guid>
{
    /// <summary>Whether this entry belongs to an <see cref="Admin"/> or a <see cref="User"/>.</summary>
    public PasswordPrincipalType PrincipalType { get; set; }

    /// <summary>Primary identifier of the owning administrator or end user.</summary>
    public Guid PrincipalId { get; set; }

    /// <summary>Salted password hash recorded at the time the password was set.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Explicit UTC timestamp preserved across EF Core audit interceptors for deterministic history ordering.</summary>
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}
