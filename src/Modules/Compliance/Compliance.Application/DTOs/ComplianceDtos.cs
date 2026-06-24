using Compliance.Domain.Enums;
using Core.Application.Common;

namespace Compliance.Application.DTOs;

// ── Regulation Profiles ──────────────────────────────────────────────────────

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

public record RecordConsentRequest(
    string PurposeId,
    ConsentAction Action,
    string ConsentVersion,
    string? IpAddress,
    string? UserAgent,
    string CollectionMethod = "settings"
);

public record ConsentStatusResponse(
    string PurposeId,
    string PurposeKey,
    string PurposeName,
    ConsentAction CurrentAction,
    bool RequiresReConsent,
    DateTime LastUpdatedAt
);

public record ConsentAnalyticsResponse(
    Dictionary<string, double> OptInRates,   // purposeKey → % opted-in
    int TotalSubjects,
    int SubjectsRequiringReConsent,
    DateTime GeneratedAt
);

// ── Data Subject Requests ─────────────────────────────────────────────────────

public record SubmitDsrRequest(
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes,
    // Subject identity — read from body (not query params)
    Guid? SubjectId,
    string? SubjectEmail,
    SubjectType? SubjectType
);

public record ReviewDsrRequest(
    bool IsApproved,
    string? Resolution
);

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

public record DsrStatusHistoryResponse(
    DsrStatus FromStatus,
    DsrStatus ToStatus,
    string? ChangedByAdminId,
    string? Notes,
    DateTime OccurredAt
);

public record DsrModuleExecutionResponse(
    string ModuleName,
    bool IsCompleted,
    int ProcessedCount,
    string? ErrorMessage,
    int RetryCount,
    DateTime? CompletedAt
);

// ── Retention Policies ────────────────────────────────────────────────────────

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

public record UpdateRetentionPolicyRequest(
    string PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
)
{ public byte[]? RowVersion { get; set; } }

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

public record RegulationCoverageResponse(
    string Code,
    string Name,
    bool IsActive,
    int TenantsUsingCount
);

public record ComplianceDashboardExportResponse(
    string? DownloadUrl,
    DateTime ExpiresAt,
    string Message
);

// ── Data Inventory ────────────────────────────────────────────────────────────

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
