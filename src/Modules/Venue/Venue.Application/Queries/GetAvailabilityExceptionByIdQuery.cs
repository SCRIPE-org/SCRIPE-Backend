using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Get availabilityException by ID — cached for 10 minutes.</summary>
public sealed record GetAvailabilityExceptionByIdQuery(string Id)
    : IQuery<Result<AvailabilityExceptionResponse>>,
        ICacheable,
        IRequireFeature
{
    /// <inheritdoc />
    public string CacheKey => $"AvailabilityExceptions:{Id}";

    /// <inheritdoc />
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
