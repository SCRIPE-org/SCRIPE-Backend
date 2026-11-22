using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Get availabilityCalendar by ID (including its weekly windows) — cached for 10 minutes.</summary>
public sealed record GetAvailabilityCalendarByIdQuery(string Id)
    : IQuery<Result<AvailabilityCalendarResponse>>,
        ICacheable,
        IRequireFeature
{
    /// <inheritdoc />
    public string CacheKey => $"AvailabilityCalendars:{Id}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
