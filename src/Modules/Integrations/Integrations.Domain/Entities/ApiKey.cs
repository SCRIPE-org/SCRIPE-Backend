using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Integrations.Domain.Entities;

/// <summary>
/// Scoped API keys for machine-to-machine integrations.
/// Key values are securely hashed before database storage following OWASP guidelines.
/// </summary>
public class ApiKey : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(10)]
    public string Prefix { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string KeyHash { get; set; } = string.Empty;

    [Required]
    public string Scopes { get; set; } = string.Empty; // Comma-separated permissions

    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public Guid TenantId { get; set; }

    public bool IsExpired => ExpiresAt.HasValue && ExpiresAt.Value < DateTime.UtcNow;
    public bool IsRevoked => RevokedAt.HasValue;
    public new bool IsActive => !IsRevoked && !IsExpired;
}
