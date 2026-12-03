using Core.Domain.Abstractions;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Classified employee document references linked to media storage (Sprint 03).
/// </summary>
public class StaffDocument : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Foreign logical key to StaffMember
    /// </summary>
    public Guid StaffMemberId { get; set; }

    public StaffDocumentType DocumentType { get; set; } = StaffDocumentType.Other;

    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Media module identifier where file bytes reside
    /// </summary>
    public string DocumentMediaId { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public long? FileSize { get; set; }

    public string? MimeType { get; set; }

    public DateTime? IssueDate { get; set; }

    public DateTime? ExpiryDate { get; set; }

    public bool IsConfidential { get; set; } = true;

    /// <summary>
    /// Informational indicator: expiry date has passed (does not alter employment status)
    /// </summary>
    public bool IsExpired => ExpiryDate.HasValue && ExpiryDate.Value.Date < DateTime.UtcNow.Date;

    /// <summary>
    /// Informational indicator: expiring within 30 days
    /// </summary>
    public bool ExpiringSoon =>
        ExpiryDate.HasValue
        && !IsExpired
        && (ExpiryDate.Value.Date - DateTime.UtcNow.Date).TotalDays <= 30;
}
