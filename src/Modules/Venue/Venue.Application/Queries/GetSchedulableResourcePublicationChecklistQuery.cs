using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Venue.Application.Queries;

/// <summary>
/// Evaluate every Slice A publication prerequisite for a schedulable resource — never
/// fail-fast, always returns the complete checklist so a caller can show every unmet
/// precondition at once. Not cached: readiness can change from other modules' writes
/// (e.g. the FacilityOperations profile becoming inactive) between polls.
/// </summary>
public sealed record GetSchedulableResourcePublicationChecklistQuery(string Id)
    : IQuery<Result<PublicationChecklistReport>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
