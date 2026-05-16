using Core.Application.Abstractions;
using Core.Application.DTOs;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Queries.Dashboard;

/// <summary>
/// Export overview dashboard data (KPI summary + recent changes) as CSV/Excel/PDF.
/// Reuses AuditExportData since all data originates from audit logs.
/// </summary>
public sealed record ExportDashboardOverviewQuery(
    string Format = "csv",
    DateTime? DateFrom = null,
    DateTime? DateTo = null
) : IRequest<Result<ExportResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.ExportReports.Enabled";
}

/// <summary>
/// Export analytics data (tenant metrics, admin distribution, login trends) as CSV/Excel/PDF.
/// </summary>
public sealed record ExportDashboardAnalyticsQuery(
    string Format = "csv",
    DateTime? DateFrom = null,
    DateTime? DateTo = null
) : IRequest<Result<ExportResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.ExportReports.Enabled";
}

/// <summary>
/// Export security data (threats, failed logins, blocked IPs) as CSV/Excel/PDF.
/// </summary>
public sealed record ExportDashboardSecurityQuery(
    string Format = "csv",
    DateTime? DateFrom = null,
    DateTime? DateTo = null
) : IRequest<Result<ExportResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Dashboard.ExportReports.Enabled";
}
