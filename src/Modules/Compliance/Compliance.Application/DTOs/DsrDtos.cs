using Compliance.Domain.Enums;

namespace Compliance.Application.DTOs;

/// <summary>
/// Request model for submitting a Data Subject Request (DSR) such as access, erasure, or rectification.
/// </summary>
/// <param name="RequestType">Type of DSR requested (Access, Erasure, Rectification, Portability).</param>
/// <param name="RegulationCode">Regulation code under which the request is lodged (e.g., GDPR, CCPA).</param>
/// <param name="RequesterNotes">Optional notes or instructions submitted by the requester.</param>
/// <param name="SubjectId">Optional unique identifier of the data subject.</param>
/// <param name="SubjectEmail">Email address of the data subject.</param>
/// <param name="SubjectType">Type of data subject (e.g., Customer, Staff, Athlete).</param>
/// <summary>
/// Represents the SubmitDsrRequest type.
/// </summary>
public record SubmitDsrRequest(
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes,
    Guid? SubjectId,
    string? SubjectEmail,
    SubjectType? SubjectType
);

/// <summary>
/// Request model for reviewing and approving or rejecting a Data Subject Request.
/// </summary>
/// <param name="IsApproved">True if the request is approved for processing; false if rejected.</param>
/// <param name="Resolution">Explanation of the resolution or reasons for rejection.</param>
/// <summary>
/// Represents the ReviewDsrRequest type.
/// </summary>
public record ReviewDsrRequest(
    bool IsApproved,
    string? Resolution
);

/// <summary>
/// Summary response model for listing Data Subject Requests across tenants.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the DSR.</param>
/// <param name="SubjectEmail">Email address of the data subject.</param>
/// <param name="SubjectType">Type of data subject.</param>
/// <param name="RequestType">Type of request (e.g., Access, Erasure).</param>
/// <param name="Status">Current processing lifecycle status.</param>
/// <param name="RegulationCode">Regulation code applicable to this request.</param>
/// <param name="Deadline">Statutory deadline date and time for fulfillment.</param>
/// <param name="DaysRemaining">Calculated days remaining until deadline expires.</param>
/// <param name="SlaPercent">Service Level Agreement elapsed percentage.</param>
/// <param name="CreatedAt">Date and time when the request was initiated.</param>
/// <param name="TenantName">Resolved tenant name, or null for platform-level requests.</param>
/// <summary>
/// Represents the DsrListResponse type.
/// </summary>
public record DsrListResponse(
    string Id,
    string SubjectEmail,
    SubjectType SubjectType,
    DsrRequestType RequestType,
    DsrStatus Status,
    string RegulationCode,
    DateTime Deadline,
    int DaysRemaining,
    int SlaPercent,
    DateTime CreatedAt,
    string? TenantName
);

/// <summary>
/// Detailed response model for an individual Data Subject Request including status history and module executions.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the DSR.</param>
/// <param name="SubjectEmail">Email address of the data subject.</param>
/// <param name="SubjectType">Type of data subject.</param>
/// <param name="RequestType">Type of request (e.g., Access, Erasure).</param>
/// <param name="Status">Current processing lifecycle status.</param>
/// <param name="RegulationCode">Regulation code applicable to this request.</param>
/// <param name="DsrDeadlineDays">Statutory SLA duration in days.</param>
/// <param name="Deadline">Calculated completion deadline.</param>
/// <param name="DaysRemaining">Days remaining before deadline breaches SLA.</param>
/// <param name="SlaPercent">SLA time elapsed percentage.</param>
/// <param name="AssignedToAdminId">Encrypted ID of the assigned compliance reviewer.</param>
/// <param name="Resolution">Final resolution summary.</param>
/// <param name="ExportFileUrl">Download URL for generated personal data archives.</param>
/// <param name="CompletedAt">Timestamp when execution completed.</param>
/// <param name="ErasureConfirmed">Whether data erasure has been verified.</param>
/// <param name="ErasureExecuteAfter">Cool-down grace period timestamp for irreversible erasure.</param>
/// <param name="RequesterNotes">Notes submitted with the request.</param>
/// <param name="StatusHistory">Audit trail of status transitions.</param>
/// <param name="ModuleExecutions">Per-module execution outcomes for distributed data processing.</param>
/// <summary>
/// Represents the DsrDetailResponse type.
/// </summary>
public record DsrDetailResponse(
    string Id,
    string SubjectEmail,
    SubjectType SubjectType,
    DsrRequestType RequestType,
    DsrStatus Status,
    string RegulationCode,
    int DsrDeadlineDays,
    DateTime Deadline,
    int DaysRemaining,
    int SlaPercent,
    string? AssignedToAdminId,
    string? Resolution,
    string? ExportFileUrl,
    DateTime? CompletedAt,
    bool ErasureConfirmed,
    DateTime? ErasureExecuteAfter,
    string? RequesterNotes,
    List<DsrStatusHistoryResponse> StatusHistory,
    List<DsrModuleExecutionResponse> ModuleExecutions
);

/// <summary>
/// Audit trail entry recording a status transition for a Data Subject Request.
/// </summary>
/// <param name="FromStatus">Status before transition.</param>
/// <param name="ToStatus">Status after transition.</param>
/// <param name="ChangedByAdminId">Encrypted ID of the admin who transitioned the state.</param>
/// <param name="Notes">Optional notes regarding the transition.</param>
/// <param name="OccurredAt">Timestamp of the transition.</param>
/// <summary>
/// Represents the DsrStatusHistoryResponse type.
/// </summary>
public record DsrStatusHistoryResponse(
    DsrStatus FromStatus,
    DsrStatus ToStatus,
    string? ChangedByAdminId,
    string? Notes,
    DateTime OccurredAt
);

/// <summary>
/// Execution status tracking for a participating module handling a Data Subject Request.
/// </summary>
/// <param name="ModuleName">Name of the target module (e.g., Identity, HRMS, Communication).</param>
/// <param name="IsCompleted">Whether the module has finished its processing.</param>
/// <param name="ProcessedCount">Count of records exported, anonymized, or deleted.</param>
/// <param name="ErrorMessage">Error message if module execution failed.</param>
/// <param name="RetryCount">Number of retry attempts executed.</param>
/// <param name="CompletedAt">Timestamp of completion.</param>
/// <summary>
/// Represents the DsrModuleExecutionResponse type.
/// </summary>
public record DsrModuleExecutionResponse(
    string ModuleName,
    bool IsCompleted,
    int ProcessedCount,
    string? ErrorMessage,
    int RetryCount,
    DateTime? CompletedAt
);
