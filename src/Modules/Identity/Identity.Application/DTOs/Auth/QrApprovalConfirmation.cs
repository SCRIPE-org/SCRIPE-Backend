namespace Identity.Application.DTOs.Auth;

/// <summary>Confirmation shown to approver before they approve/reject</summary>
public sealed record QrApprovalConfirmation(
    string SessionId,
    string InitiatorIp,
    string? InitiatorBrowser,
    string? InitiatorOs,
    DateTime SessionCreatedAt
);
