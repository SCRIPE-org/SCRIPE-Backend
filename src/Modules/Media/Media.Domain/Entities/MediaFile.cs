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

    public Guid TenantId { get; set; }

    // Navigation
    public virtual MediaFolder? Folder { get; set; }
}
