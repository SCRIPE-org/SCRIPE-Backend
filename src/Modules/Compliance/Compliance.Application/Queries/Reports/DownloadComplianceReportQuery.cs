using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Reports;

public record DownloadComplianceReportQuery(
    Guid ReportId,
    string TenantIdEncrypted,
    string Format
) : IQuery<ReportFileDownload>;
