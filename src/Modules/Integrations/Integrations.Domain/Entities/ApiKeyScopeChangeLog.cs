using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Integrations.Domain.Entities;

/// <summary>
/// Immutable audit log of all scope changes to an API key.
/// </summary>
public class ApiKeyScopeChangeLog : Entity<Guid>
{
    public Guid ApiKeyId { get; set; }
    public virtual ApiKey ApiKey { get; set; } = default!;

    /// <summary>
    /// Denormalized owning tenant identifier mirrored from <see cref="ApiKey.TenantId"/>
    /// for direct B-tree indexed Row-Level Security enforcement.
    /// </summary>
    public Guid TenantId { get; set; }

    [Required]
    public string PreviousScopes { get; set; } = string.Empty;

    [Required]
    public string NewScopes { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    [Required]
    [MaxLength(100)]
    public string ChangedByUserId { get; set; } = string.Empty;

    [MaxLength(100)]
    public string ChangedByUserName { get; set; } = string.Empty;
}
