namespace Hrms.Application.DTOs;

public record StaffDocumentResponse(
    string Id,
    string StaffMemberId,
    string DocumentType,
    string Title,
    string DocumentMediaId,
    string FileName,
    long? FileSize,
    string? MimeType,
    DateTime? IssueDate,
    DateTime? ExpiryDate,
    bool IsConfidential,
    string? Notes,
    bool IsExpired,
    bool ExpiringSoon,
    DateTime CreatedAt
);

public record CreateStaffDocumentRequest(
    string StaffMemberId,
    string DocumentType,
    string Title,
    string DocumentMediaId,
    string FileName,
    long? FileSize,
    string? MimeType,
    DateTime? IssueDate,
    DateTime? ExpiryDate,
    bool IsConfidential,
    string? Notes
);
