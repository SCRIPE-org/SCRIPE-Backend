using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Media.Domain.Entities;

public class MediaAccessGrant : AuditableEntity<Guid>
{
    public Guid MediaFileId { get; set; }

    public Guid GrantedToUserId { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public Guid TenantId { get; set; }

    // Navigation
    public virtual MediaFile MediaFile { get; set; } = null!;
}
