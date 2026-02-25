using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Stores email/SMS/push message templates with Scriban template syntax.
/// Templates can be global (TenantId = null) or tenant-specific overrides.
/// Supports conditionals, loops, filters, and nested objects via Scriban engine.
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
    /// Channel: Email, SMS, or Push
    /// </summary>
    public MessageChannel Channel { get; set; }

    /// <summary>
    /// Email subject with template variables. Null for SMS/Push.
    /// </summary>
    [MaxLength(500)]
    public string? Subject { get; set; }

    /// <summary>
    /// Template body (HTML for email, plain text for SMS/Push) with Scriban template syntax.
    /// Supports: {{ variable }}, {{ if condition }}...{{ end }}, {{ for item in list }}...{{ end }},
    /// {{ value | filter }}, {{ object.property }}.
    /// </summary>
    [Required]
    [MaxLength(50000)]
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
    public new bool IsActive { get; set; } = true;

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
    /// Structured JSON array of placeholder definitions.
    /// Example: [{"key":"userName","type":"text","required":true,"sample":"Ahmed"},
    ///           {"key":"items","type":"list","required":false,"sample":"[{\"name\":\"Item1\"}]"}]
    /// Supported types: text, number, date, boolean, list, object
    /// </summary>
    [MaxLength(4000)]
    public string? PlaceholderSchema { get; set; }

    /// <summary>
    /// Optional CSS design variables for theme-able templates.
    /// JSON object: {"primaryColor":"#3b82f6","secondaryColor":"#64748b","fontFamily":"Inter","fontSize":"14px"}
    /// </summary>
    [MaxLength(2000)]
    public string? DesignVariables { get; set; }

    /// <summary>
    /// Version number — auto-incremented on each update.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Category for organizing templates: Transactional, Marketing, Notification, etc.
    /// </summary>
    [MaxLength(50)]
    public string? Category { get; set; }

    /// <summary>
    /// Comma-separated tags for filtering and search.
    /// </summary>
    [MaxLength(500)]
    public string? Tags { get; set; }

    /// <summary>
    /// How many times this template was used to send an email.
    /// </summary>
    public int UsageCount { get; set; } = 0;

    /// <summary>
    /// Last time this template was used to send an email.
    /// </summary>
    public DateTime? LastUsedAt { get; set; }
}

/// <summary>
/// Supported messaging channels for templates.
/// </summary>
public enum MessageChannel
{
    Email = 0,
    SMS = 1,
    Push = 2,
}
