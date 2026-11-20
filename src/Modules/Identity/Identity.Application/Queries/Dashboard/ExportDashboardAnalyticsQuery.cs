using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Export analytics data (tenant metrics, admin distribution, login trends) as CSV/Excel/PDF.
/// </summary>
public sealed record ExportDashboardAnalyticsQuery(
    string Format = "csv",
    DateTime? DateFrom = null,
    DateTime? DateTo = null
) : IQuery<Result<ExportResult>>, IRequireFeature
{
    /// <summary>Gets the feature flag name required to execute this query.</summary>
    public string RequiredFeatureName => "Identity.Dashboard.ExportReports.Enabled";
}
