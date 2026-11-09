using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get availabilityCalendars with pagination, optionally scoped to one resource (the natural
/// filter for this resource — a calendar always governs exactly one <c>SchedulableResource</c>).
/// </summary>
public sealed record GetAvailabilityCalendarsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ResourceId = null
) : IQuery<Result<PagedResult<AvailabilityCalendarListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Venue.Enabled";
}

/// <summary>Get availabilityCalendar by ID (including its weekly windows) — cached for 10 minutes.</summary>
/// <summary>
/// Represents the GetAvailabilityCalendarByIdQuery type.
/// </summary>
public sealed record GetAvailabilityCalendarByIdQuery(string Id)
    : IQuery<Result<AvailabilityCalendarResponse>>,
        ICacheable,
        IRequireFeature
{
    public string CacheKey => $"AvailabilityCalendars:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
    public string RequiredFeatureName => "Venue.Enabled";
}
