using Core.Application.Abstractions;
using Core.Application.Common;
using ResourceSchedulingBooking.Application.DTOs;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// One authoritative local calendar day for an explicit, bounded resource set. The handler owns
/// local-day-to-UTC conversion so DST and ambiguous/nonexistent wall-clock rules stay server-side.
/// </summary>
public sealed record GetOperationsCalendarQuery(
    DateOnly? DateLocal,
    string TimeZoneId,
    IReadOnlyList<string> ResourceIds)
    : IQuery<Result<OperationsCalendarResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}
