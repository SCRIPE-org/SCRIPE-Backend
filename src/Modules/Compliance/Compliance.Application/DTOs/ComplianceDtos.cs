namespace Compliance.Application.DTOs;

// â”€â”€ Compliance Dashboard â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Aggregated operational metrics for the compliance executive dashboard.
/// </summary>
/// <param name="OpenDsrCount">Total count of unresolved Data Subject Requests.</param>
/// <param name="PendingDsrCount">Count of Data Subject Requests awaiting initial review.</param>
/// <param name="OverdueDsrCount">Count of Data Subject Requests that have breached statutory deadlines.</param>
/// <param name="SlaCompliancePercent">Percentage of Data Subject Requests resolved within SLA limits.</param>
/// <param name="ConsentOptInRate">Overall consent opt-in percentage across all active purposes.</param>
/// <param name="SubjectsRequiringReConsent">Count of data subjects requiring updated consent acceptance.</param>
/// <param name="RegulationCoverage">Breakdown of regulatory framework coverage across tenants.</param>
/// <param name="RecentDsrs">Recent Data Subject Requests requiring attention.</param>
/// <summary>
/// Represents the ComplianceDashboardResponse type.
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
/// Summary metrics for regulatory framework adoption across tenant organizations.
/// </summary>
/// <param name="Code">Regulation code (e.g., GDPR, CCPA, PDPL).</param>
/// <param name="Name">Display name of the regulation.</param>
/// <param name="IsActive">Whether the regulation profile is currently active in the platform.</param>
/// <param name="TenantsUsingCount">Number of tenants currently governed by this regulation.</param>
/// <summary>
/// Represents the RegulationCoverageResponse type.
/// </summary>
public record RegulationCoverageResponse(
    string Code,
    string Name,
    bool IsActive,
    int TenantsUsingCount
);

/// <summary>
/// Response payload for an asynchronous export request of compliance dashboard metrics.
/// </summary>
/// <param name="DownloadUrl">Temporary signed URL to download the exported archive.</param>
/// <param name="ExpiresAt">Expiration timestamp of the download URL.</param>
/// <param name="Message">Status or informational message regarding the export generation.</param>
/// <summary>
/// Represents the ComplianceDashboardExportResponse type.
/// </summary>
public record ComplianceDashboardExportResponse(
    string? DownloadUrl,
    DateTime ExpiresAt,
    string Message
);

// â”€â”€ Data Inventory â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Article 30 Record of Processing Activities (ROPA) data inventory field entry.
/// Maps entity fields across modules to data categories, retention rules, and legal bases.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the inventory item.</param>
/// <param name="ModuleName">Source module owning the entity (e.g., Identity, HRMS, CustomFields).</param>
/// <param name="EntityName">Domain entity name.</param>
/// <param name="FieldName">Property or field name.</param>
/// <param name="Description">Functional purpose and processing description.</param>
/// <param name="DataCategory">Data classification category (e.g., PII, Financial, Health, Technical).</param>
/// <param name="IsAnonymizedOnErasure">Whether this field is anonymized during GDPR erasure executions.</param>
/// <param name="IsIncludedInExport">Whether this field is included in GDPR Article 15/20 data exports.</param>
/// <param name="LegalBasis">Applicable legal processing basis under data privacy regulations.</param>
/// <param name="IsGlobal">Whether this field represents global platform data or tenant-isolated data.</param>
/// <summary>
/// Represents the DataInventoryItemResponse type.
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

// â”€â”€ Compliance Reports â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Metadata and status for an audit-ready compliance or regulatory assessment report.
/// </summary>
/// <param name="Id">Encrypted unique identifier of the compliance report.</param>
/// <param name="ReportType">Category or format of report (e.g., DsrSummary, ConsentAudit, DataProtectionImpact).</param>
/// <param name="Title">Descriptive report title.</param>
/// <param name="RegulationCode">Regulation code associated with the report scope.</param>
/// <param name="PeriodStart">Start date of the audit coverage period.</param>
/// <param name="PeriodEnd">End date of the audit coverage period.</param>
/// <param name="FileUrl">Secure download URL for the generated report document.</param>
/// <param name="FileSizeBytes">Size of the generated file in bytes.</param>
/// <param name="IsReady">Whether document compilation is complete and ready for download.</param>
/// <param name="GeneratedAt">Timestamp when the report file was compiled.</param>
/// <param name="TenantName">Resolved tenant name, or null for platform-wide reports.</param>
/// <summary>
/// Represents the ComplianceReportResponse type.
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
    DateTime? GeneratedAt,
    string? TenantName
);

/// <summary>
/// Request parameters for generating a new compliance assessment or audit report.
/// </summary>
/// <param name="ReportType">Type of compliance report to generate.</param>
/// <param name="RegulationCode">Optional regulation code to scope the audit.</param>
/// <param name="PeriodStart">Optional start date for the audit observation window.</param>
/// <param name="PeriodEnd">Optional end date for the audit observation window.</param>
/// <summary>
/// Represents the GenerateReportRequest type.
/// </summary>
public record GenerateReportRequest(
    string ReportType,
    string? RegulationCode,
    DateTime? PeriodStart,
    DateTime? PeriodEnd
);

/// <summary>
/// Binary stream payload and HTTP header metadata for downloading a generated compliance report.
/// </summary>
/// <param name="Content">Raw byte array content of the report file.</param>
/// <param name="ContentType">MIME content type (e.g., application/pdf, text/csv).</param>
/// <param name="FileName">Sanitized download file name.</param>
/// <summary>
/// Represents the ReportFileDownload type.
/// </summary>
public record ReportFileDownload(
    byte[] Content,
    string ContentType,
    string FileName
);
