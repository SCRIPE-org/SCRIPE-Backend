using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Reports.DTOs;

namespace CRM.Application.Reports.Queries;

/// <summary>
/// Query retrieving D4-scoped commercial pipeline, lead conversion funnel, and win/loss analytics (SCRIPE-745).
/// </summary>
public sealed record GetPipelineReportQuery(
    string? CurrencyCode = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<PipelineReportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
