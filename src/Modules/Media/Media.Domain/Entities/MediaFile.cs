using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Media.Domain.Entities;

/// <summary>
/// Domain entity representing a stored media file.
/// </summary>
public class MediaFile : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long Size { get; set; }

    [Required]
    [MaxLength(1024)]
    public string StoragePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(2048)]
    public string PublicUrl { get; set; } = string.Empty;

    public Guid? FolderId { get; set; }

    /// <summary>
    /// Owning tenant. Null represents a genuinely tenant-global asset (e.g. a
    /// tenant branding logo/favicon, which is displayed on that tenant's public,
    /// unauthenticated login page by design, or a system-wide default asset
    /// uploaded with no tenant context). <c>BaseDbContext</c>'s tenant query
    /// filter treats a null TenantId as visible to every caller — including
    /// anonymous ones — which is exactly the intended behavior for those two
    /// cases and only those two cases. Do not default to null for anything
    /// that isn't meant to be publicly visible.
    /// </summary>
    public Guid? TenantId { get; set; }

    // Navigation
    public virtual MediaFolder? Folder { get; set; }
}
