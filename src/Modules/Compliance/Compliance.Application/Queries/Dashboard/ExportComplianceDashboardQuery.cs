using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dashboard;

/// <summary>
/// Exports the Compliance Executive Dashboard (<c>compliance.dashboard</c>) via
/// <see cref="Core.Application.Documents.IDocumentGenerationService"/> into PDF, XLSX, CSV, or JSON.
/// </summary>
public sealed record ExportComplianceDashboardQuery(
    Guid? TenantId,
    string Format = "csv",
    string Locale = "en"
) : IQuery<Result<ReportFileDownload>>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
