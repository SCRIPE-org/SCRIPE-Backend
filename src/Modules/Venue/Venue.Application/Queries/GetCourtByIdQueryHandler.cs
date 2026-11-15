using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Entities;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for <see cref="GetCourtByIdQuery"/> utilizing the generated <c>court.ToDto()</c> extension method.
/// </summary>
public sealed class GetCourtByIdQueryHandler : IRequestHandler<GetCourtByIdQuery, Result<CourtDto>>
{
    private readonly Func<Guid, CancellationToken, Task<Court?>> _courtSource;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCourtByIdQueryHandler"/>.
    /// </summary>
    /// <param name="courtSource">Optional asynchronous delegate resolving a court by identifier.</param>
    public GetCourtByIdQueryHandler(
        Func<Guid, CancellationToken, Task<Court?>>? courtSource = null
    )
    {
        _courtSource = courtSource ?? ((_, _) => Task.FromResult<Court?>(null));
    }

    /// <summary>
    /// Retrieves a single court by identifier and projects it to <see cref="CourtDto"/>.
    /// </summary>
    /// <param name="request">The incoming court-by-id query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="Result{T}"/> containing the court DTO or a not-found error.</returns>
    public async Task<Result<CourtDto>> Handle(GetCourtByIdQuery request, CancellationToken ct)
    {
        var court = await _courtSource(request.Id, ct);
        if (court is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Court not found.");
        }

        // Direct extension method invocation bridged via CourtMapModel
        return Result<CourtDto>.Success(court.ToDto());
    }
}
