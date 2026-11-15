using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>
/// Get availabilityExceptions with pagination, optionally scoped to one resource (the natural
/// filter — an exception always applies to exactly one <c>SchedulableResource</c>).
/// </summary>
public sealed record GetAvailabilityExceptionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? ResourceId = null
) : IQuery<Result<PagedResult<AvailabilityExceptionListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Venue.Enabled";
}
