using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Media.Domain.Entities;

/// <summary>
/// Domain entity representing a directory folder for organizing media files.
/// </summary>
public class MediaFolder : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public Guid? ParentFolderId { get; set; }

    public Guid TenantId { get; set; }

    // Navigation
    public virtual MediaFolder? ParentFolder { get; set; }
    public virtual ICollection<MediaFolder> SubFolders { get; set; } = new List<MediaFolder>();
}
