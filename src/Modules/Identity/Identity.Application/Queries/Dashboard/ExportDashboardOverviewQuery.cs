using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Export overview dashboard data (KPI summary + recent changes) as CSV/Excel/PDF.
/// Reuses AuditExportData since all data originates from audit logs.
/// </summary>
public sealed record ExportDashboardOverviewQuery(
    string Format = "csv",
    DateTime? DateFrom = null,
    DateTime? DateTo = null
) : IQuery<Result<ExportResult>>, IRequireFeature
{
    /// <summary>Gets the feature flag name required to execute this query.</summary>
    public string RequiredFeatureName => "Identity.Dashboard.ExportReports.Enabled";
}
