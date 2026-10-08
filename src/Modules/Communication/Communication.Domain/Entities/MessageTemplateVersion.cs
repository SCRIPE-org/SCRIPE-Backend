using System.ComponentModel.DataAnnotations;

namespace Communication.Domain.Entities;

/// <summary>
/// Represents the MessageTemplateVersion type.
/// </summary>
public class MessageTemplateVersion : AuditableEntity<Guid>
{
    public Guid TemplateId { get; set; }
    public int VersionNumber { get; set; }

    [MaxLength(200)]
    public string? Subject { get; set; }

    public string? BodyHtml { get; set; }
    public string? BodyText { get; set; }

    [MaxLength(1000)]
    public string? Variables { get; set; } // JSON array of variable names

    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public bool IsImmutable { get; set; }

    // Navigation
    public virtual MessageTemplate Template { get; set; } = null!;
}
