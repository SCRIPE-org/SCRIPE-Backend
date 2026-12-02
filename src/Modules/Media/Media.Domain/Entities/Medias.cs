using System.ComponentModel.DataAnnotations;

namespace Media.Domain.Entities;

/// <summary>
/// Medias entity - Pure data class.
/// </summary>
public class Medias : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Owning tenant. Set from <c>ICurrentUser.TenantId</c> at creation time and
    /// never re-derived afterwards. <c>BaseDbContext</c>'s ambient tenant query
    /// filter (<c>TenantId == null || TenantId == CurrentTenantId</c>) applies to
    /// this entity automatically the same way it does for <see cref="MediaFile"/>
    /// — purely because a property named exactly <c>TenantId</c> of type
    /// <c>Guid?</c> exists here; see <c>BaseDbContext.ApplyTenantFilters</c>. A
    /// null value follows the same "system-level, visible to a caller with no
    /// tenant context" semantics as <see cref="MediaFile.TenantId"/> — it is not
    /// a general-purpose "public" escape hatch.
    /// </summary>
    public Guid? TenantId { get; set; }
}
