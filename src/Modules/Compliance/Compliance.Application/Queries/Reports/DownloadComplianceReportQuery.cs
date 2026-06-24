using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query to fetch download compliance report information.
/// </summary>
public sealed record DownloadComplianceReportQuery(
    Guid ReportId,
    string TenantIdEncrypted,
    string Format
) : IQuery<Result<ReportFileDownload>>;
