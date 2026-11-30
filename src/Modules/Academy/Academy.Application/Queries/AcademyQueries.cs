using Academy.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

/// <summary>
/// Query to fetch the Academy overview and operating limits.
/// Gated by Academy.Enabled via IRequireFeature.
/// </summary>
public sealed record GetAcademyOverviewQuery
    : IQuery<Result<AcademyOverviewResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}
