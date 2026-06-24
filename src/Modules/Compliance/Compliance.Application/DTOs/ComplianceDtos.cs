using Compliance.Domain.Enums;
using Core.Application.Common;

namespace Compliance.Application.DTOs;

// ── Regulation Profiles ──────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a regulation profile response.
/// </summary>
public record RegulationProfileResponse(
    string Id,
    string Code,
    string Name,
    string? Jurisdiction,
    int DsrDeadlineDays,
    string? ReferenceUrl,
    bool IsActive,
    List<ConsentPurposeResponse> Purposes
);

/// <summary>
/// Data transfer object representing a consent purpose response.
/// </summary>
public record ConsentPurposeResponse(
    string Id,
    string Key,
    string Name,
    string? NameAr,
    string? Description,
    string LegalBasis,
    bool IsRequired,
    int SortOrder
);

// ── Consent ──────────────────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a record consent request.
/// </summary>
public record RecordConsentRequest(
    string PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod = "settings"
);

/// <summary>
/// Data transfer object representing a consent status response.
/// </summary>
public record ConsentStatusResponse(
    string PurposeId,
    string PurposeKey,
    string PurposeName,
    ConsentAction CurrentAction,
    bool RequiresReConsent,
    DateTime LastUpdatedAt
);

/// <summary>
/// Data transfer object representing a consent analytics response.
/// </summary>
public record ConsentAnalyticsResponse(
    Dictionary<string, double> OptInRates,   // purposeKey → % opted-in
    int TotalSubjects,
    int SubjectsRequiringReConsent,
    DateTime GeneratedAt
);

// ── Data Subject Requests ─────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a submit dsr request.
/// </summary>
public record SubmitDsrRequest(
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes,
    // Subject identity — read from body (not query params)
    Guid? SubjectId,
    string? SubjectEmail,
    SubjectType? SubjectType
);

/// <summary>
/// Data transfer object representing a review dsr request.
/// </summary>
public record ReviewDsrRequest(
    bool IsApproved,
    string? Resolution
);

/// <summary>
/// Data transfer object representing a dsr list response.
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
    DateTime CreatedAt
);

/// <summary>
/// Data transfer object representing a dsr detail response.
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
/// Data transfer object representing a dsr status history response.
/// </summary>
public record DsrStatusHistoryResponse(
    DsrStatus FromStatus,
    DsrStatus ToStatus,
    string? ChangedByAdminId,
    string? Notes,
    DateTime OccurredAt
);

/// <summary>
/// Data transfer object representing a dsr module execution response.
/// </summary>
public record DsrModuleExecutionResponse(
    string ModuleName,
    bool IsCompleted,
    int ProcessedCount,
    string? ErrorMessage,
    int RetryCount,
    DateTime? CompletedAt
);

// ── Retention Policies ────────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a retention policy response.
/// </summary>
public record RetentionPolicyResponse(
    string Id,
    RetentionCategory Category,
    int RetentionDays,
    int MinRetentionDays,
    int MaxRetentionDays,
    string ExpiryAction,
    DateTime NextEvaluationAt,
    bool IsActive,
    List<RetentionExecutionResponse> RecentExecutions
);

/// <summary>
/// Data transfer object representing a update retention policy request.
/// </summary>
public record UpdateRetentionPolicyRequest(
    string PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
)
{ public byte[]? RowVersion { get; set; } }

/// <summary>
/// Data transfer object representing a retention execution response.
/// </summary>
public record RetentionExecutionResponse(
    string Id,
    int RecordsProcessed,
    int RecordsAnonymized,
    int RecordsDeleted,
    bool IsSuccessful,
    string? ErrorMessage,
    DateTime StartedAt,
    DateTime? CompletedAt
);

// ── Compliance Dashboard ──────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a compliance dashboard response.
/// </summary>
public record ComplianceDashboardResponse(
    int OpenDsrCount,
    int PendingDsrCount,
    int OverdueDsrCount,
    double SlaCompliancePercent,
    int ConsentOptInRate,
    int SubjectsRequiringReConsent,
    List<RegulationCoverageResponse> RegulationCoverage,
    List<DsrListResponse> RecentDsrs
);

/// <summary>
/// Data transfer object representing a regulation coverage response.
/// </summary>
public record RegulationCoverageResponse(
    string Code,
    string Name,
    bool IsActive,
    int TenantsUsingCount
);

/// <summary>
/// Data transfer object representing a compliance dashboard export response.
/// </summary>
public record ComplianceDashboardExportResponse(
    string? DownloadUrl,
    DateTime ExpiresAt,
    string Message
);

// ── Data Inventory ────────────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a data inventory item response.
/// </summary>
public record DataInventoryItemResponse(
    string Id,
    string ModuleName,
    string EntityName,
    string FieldName,
    string? Description,
    string DataCategory,
    bool IsAnonymizedOnErasure,
    bool IsIncludedInExport,
    string LegalBasis
);

// ── Compliance Reports ────────────────────────────────────────────────────────

/// <summary>
/// Data transfer object representing a compliance report response.
/// </summary>
public record ComplianceReportResponse(
    string Id,
    string ReportType,
    string? Title,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd,
    string? FileUrl,
    long? FileSizeBytes,
    bool IsReady,
    DateTime? GeneratedAt
);

/// <summary>
/// Data transfer object representing a generate report request.
/// </summary>
public record GenerateReportRequest(
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
);

/// <summary>
/// Result of a report download query � carries ready-to-stream file data.
/// Controller calls: return File(result.Content, result.ContentType, result.FileName)
/// No format logic belongs in the controller.
/// </summary>
public record ReportFileDownload(
    byte[] Content,
    string ContentType,
    string FileName
);
