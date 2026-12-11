using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Reports;

/// <summary>
/// Query criteria record used to fetch records for download compliance report query.
/// Contains fields such as ReportId, TenantIdEncrypted, Format.
/// </summary>
public sealed record DownloadComplianceReportQuery(
    Guid ReportId,
    string TenantIdEncrypted,
    string Format,
    string Locale = "en"
) : IQuery<Result<ReportFileDownload>>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
