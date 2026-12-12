using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Query criteria record used to fetch records for get regulations query.
/// Capsulates parameters passed from the controller layer down to mediator handlers.
/// </summary>
public sealed record GetRegulationsQuery
    : IQuery<Result<List<RegulationProfileResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
