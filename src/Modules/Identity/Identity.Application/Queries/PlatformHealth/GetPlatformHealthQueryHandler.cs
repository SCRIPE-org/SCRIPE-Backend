using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.PlatformHealth;

namespace Identity.Application.Queries.PlatformHealth;

/// <summary>
/// Handler for GetPlatformHealthQuery - delegates platform vitals sampling to IPlatformHealthService.
/// </summary>
public sealed class GetPlatformHealthQueryHandler
    : IRequestHandler<GetPlatformHealthQuery, PlatformHealthResponse>
{
    private readonly IPlatformHealthService _platformHealthService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetPlatformHealthQueryHandler"/>.
    /// </summary>
    /// <param name="platformHealthService">Service for probing platform runtime, database, and module health.</param>
    public GetPlatformHealthQueryHandler(IPlatformHealthService platformHealthService)
    {
        _platformHealthService = platformHealthService;
    }

    /// <summary>
    /// Handles <see cref="GetPlatformHealthQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<PlatformHealthResponse> Handle(
        GetPlatformHealthQuery request,
        CancellationToken ct
    )
    {
        var response = await _platformHealthService.GetHealthAsync(ct);
        return response;
    }
}
