using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

public record DownloadComplianceReportQuery(
    Guid ReportId,
    string TenantIdEncrypted,
    string Format
) : IRequest<Result<ReportFileDownload>>;
