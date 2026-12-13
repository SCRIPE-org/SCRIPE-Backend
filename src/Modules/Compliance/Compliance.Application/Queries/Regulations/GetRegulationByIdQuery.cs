using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Query criteria record used to fetch records for get regulation by id query.
/// Contains fields such as Id.
/// </summary>
public sealed record GetRegulationByIdQuery(string Id)
    : IQuery<Result<RegulationProfileResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
