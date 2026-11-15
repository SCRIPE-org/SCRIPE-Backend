using AstraFlow.Mediator;
using Core.Application.Common;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Entities;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for <see cref="GetCourtsQuery"/> showcasing compile-time <c>[AstraGenerateMapping]</c> in-memory execution.
/// Does not require runtime <c>IMapper</c> dependency injection or reflection lookups.
/// </summary>
public sealed class GetCourtsQueryHandler : IRequestHandler<GetCourtsQuery, Result<List<CourtDto>>>
{
    private readonly Func<CancellationToken, Task<IReadOnlyList<Court>>> _courtSource;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCourtsQueryHandler"/>.
    /// </summary>
    /// <param name="courtSource">Optional asynchronous delegate supplying court entities.</param>
    public GetCourtsQueryHandler(
        Func<CancellationToken, Task<IReadOnlyList<Court>>>? courtSource = null
    )
    {
        _courtSource =
            courtSource ?? (_ => Task.FromResult<IReadOnlyList<Court>>(Array.Empty<Court>()));
    }

    /// <summary>
    /// Retrieves all courts from the configured source and projects them to <see cref="CourtDto"/> instances.
    /// </summary>
    /// <param name="request">The incoming courts query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="Result{T}"/> containing the mapped list of court DTOs.</returns>
    public async Task<Result<List<CourtDto>>> Handle(GetCourtsQuery request, CancellationToken ct)
    {
        var courts = await _courtSource(ct);

        // Architectural Rule: [AstraGenerateMapping] executes strictly in-memory on materialized records.
        // Direct static call: zero reflection, Native AOT trim-safe.
        var dtos = courts.Select(c => c.ToDto()).ToList();

        return Result<List<CourtDto>>.Success(dtos);
    }
}
