using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:N Personal operational HMAC-SHA256 webhook endpoint subscribed to personal tactical/booking/security events.
/// </summary>
public class AdminWebhook : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier.</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Friendly webhook name (e.g., Slack Tactical Analysis Channel).</summary>
    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Destination HTTPS endpoint URL.</summary>
    [Required]
    [MaxLength(500)]
    public string TargetUrl { get; set; } = string.Empty;

    /// <summary>SHA-256 hash of the HMAC signing secret.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(128)]
    public string SecretHash { get; set; } = string.Empty;

    /// <summary>JSON array of subscribed personal event topics.</summary>
    [MaxLength(2000)]
    public string SubscribedEventsJson { get; set; } = "[]";

    /// <summary>UTC timestamp of the last webhook delivery attempt.</summary>
    public DateTime? LastDeliveryAtUtc { get; set; }

    /// <summary>HTTP status code returned by the last webhook delivery attempt.</summary>
    public int? LastDeliveryStatusCode { get; set; }
}
