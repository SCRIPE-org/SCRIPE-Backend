namespace Entitlements.Application.DTOs.Leads;

/// <summary>
/// Response DTO for a single lead communication log entry.
/// Represents an immutable audit record of an outbound email sent to a platform lead.
/// </summary>
public sealed record LeadCommunicationLogResponse(
    string Id,
    string Subject,
    string BodyHtml,
    string BodyText,
    string SentByAdminName,
    DateTime SentAt,
    string Status,           // "Pending" | "Sent" | "Failed"
    string? TemplateKey,
    string RecipientEmail,
    string RecipientName
);
