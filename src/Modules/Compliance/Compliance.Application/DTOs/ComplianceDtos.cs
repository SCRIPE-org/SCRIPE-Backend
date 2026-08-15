using Compliance.Domain.Enums;
using Core.Application.Common;

namespace Compliance.Application.DTOs;

// ── Regulation Profiles ──────────────────────────────────────────────────────

/// <summary>
/// Defines utility methods and parameters for the Regulation Profile Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Consent Purpose Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Record Consent Request component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Consent Status Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Consent Analytics Response component within the identity, billing, or system layers.
/// </summary>
public record ConsentAnalyticsResponse(
    Dictionary<string, double> OptInRates,   // purposeKey → % opted-in
    int TotalSubjects,
    int SubjectsRequiringReConsent,
    DateTime GeneratedAt
);

// ── Data Subject Requests ─────────────────────────────────────────────────────

/// <summary>
/// Defines utility methods and parameters for the Submit Dsr Request component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Review Dsr Request component within the identity, billing, or system layers.
/// </summary>
public record ReviewDsrRequest(
    bool IsApproved,
    string? Resolution
);

/// <summary>
/// Defines utility methods and parameters for the Dsr List Response component within the identity, billing, or system layers.
/// </summary>
/// <param name="TenantName">
/// Resolved tenant display name, or null when this is a platform-level/global DSR (see
/// <see cref="Compliance.Domain.Entities.DataSubjectRequest.TenantId"/>). Needed because the
/// Compliance module's DSR list is cross-tenant by design (Super Admin sees every tenant's rows
/// via a null tenant filter) -- without this, a cross-tenant list is unusable: there is no way
/// to tell which tenant (or "platform-level, no tenant") a given row belongs to.
/// </param>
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
/// Defines utility methods and parameters for the Dsr Detail Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Dsr Status History Response component within the identity, billing, or system layers.
/// </summary>
public record DsrStatusHistoryResponse(
    DsrStatus FromStatus,
    DsrStatus ToStatus,
    string? ChangedByAdminId,
    string? Notes,
    DateTime OccurredAt
);

/// <summary>
/// Defines utility methods and parameters for the Dsr Module Execution Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Retention Policy Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Update Retention Policy Request component within the identity, billing, or system layers.
/// </summary>
public record UpdateRetentionPolicyRequest(
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
)
{ public byte[]? RowVersion { get; set; } }

/// <summary>
/// Defines utility methods and parameters for the Retention Execution Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Compliance Dashboard Response component within the identity, billing, or system layers.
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
/// Defines utility methods and parameters for the Regulation Coverage Response component within the identity, billing, or system layers.
/// </summary>
public record RegulationCoverageResponse(
    string Code,
    string Name,
    bool IsActive,
    int TenantsUsingCount
);

/// <summary>
/// Defines utility methods and parameters for the Compliance Dashboard Export Response component within the identity, billing, or system layers.
/// </summary>
public record ComplianceDashboardExportResponse(
    string? DownloadUrl,
    DateTime ExpiresAt,
    string Message
);

// ── Data Inventory ────────────────────────────────────────────────────────────

/// <summary>
/// Defines utility methods and parameters for the Data Inventory Item Response component within the identity, billing, or system layers.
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
    string LegalBasis,
    bool IsGlobal
);

// ── Compliance Reports ────────────────────────────────────────────────────────

/// <summary>
/// Defines utility methods and parameters for the Compliance Report Response component within the identity, billing, or system layers.
/// </summary>
/// <param name="TenantName">
/// Resolved tenant display name, or null when this is a platform-level/global report (see
/// <see cref="Compliance.Domain.Entities.ComplianceReport.TenantId"/>). Needed because the
/// Compliance module's report list is cross-tenant by design -- without this, a cross-tenant
/// list is unusable: there is no way to tell which tenant (or "platform-level, no tenant") a
/// given row belongs to.
/// </param>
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
    DateTime? GeneratedAt,
    string? TenantName
);

/// <summary>
/// Defines utility methods and parameters for the Generate Report Request component within the identity, billing, or system layers.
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
