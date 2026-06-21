using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

public sealed record DownloadComplianceReportQuery(
    Guid ReportId,
    string TenantIdEncrypted,
    string Format
) : IQuery<Result<ReportFileDownload>>;
