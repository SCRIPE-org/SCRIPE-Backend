using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Stores email/SMS message templates in the database with {{placeholder}} variables.
/// Templates can be global (TenantId = null) or tenant-specific overrides.
/// </summary>
public class MessageTemplate : AuditableEntity<Guid>
{
    /// <summary>
    /// Unique key for this template, e.g. "welcome_email", "password_reset"
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = null!;

    /// <summary>
    /// Channel: Email or SMS
    /// </summary>
    public MessageChannel Channel { get; set; }

    /// <summary>
    /// Email subject with {{placeholder}} variables. Null for SMS.
    /// </summary>
    [MaxLength(500)]
    public string? Subject { get; set; }

    /// <summary>
    /// Template body (HTML for email, plain text for SMS) with {{placeholder}} variables.
    /// </summary>
    [Required]
    [MaxLength(10000)]
    public string Body { get; set; } = null!;

    /// <summary>
    /// Language code: "en" or "ar"
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string Language { get; set; } = "en";

    /// <summary>
    /// Whether this template is active and can be used for sending.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// If null, this is a global/system template.
    /// If set, this is a tenant-specific override of a global template with the same Key.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Human-friendly description shown in the admin panel.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// JSON array of valid placeholder names, e.g. ["userName","tenantName","resetLink"]
    /// </summary>
    [MaxLength(2000)]
    public string? AvailablePlaceholders { get; set; }
}

/// <summary>
/// Supported messaging channels for templates.
/// </summary>
public enum MessageChannel
{
    Email = 0,
    SMS = 1,
}
