using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Venue.Application.Queries;

/// <summary>
/// Operator query to inspect the status of guest access for a reservation.
/// </summary>
public sealed record GetGuestAccessStatusQuery(string EncryptedReservationId)
    : IQuery<Result<GuestAccessStatusResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
