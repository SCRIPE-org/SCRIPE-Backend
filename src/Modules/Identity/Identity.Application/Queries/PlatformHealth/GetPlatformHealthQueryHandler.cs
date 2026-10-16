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

    public GetPlatformHealthQueryHandler(IPlatformHealthService platformHealthService)
    {
        _platformHealthService = platformHealthService;
    }

    public async Task<PlatformHealthResponse> Handle(
        GetPlatformHealthQuery request,
        CancellationToken ct
    )
    {
        var response = await _platformHealthService.GetHealthAsync(ct);
        return response;
    }
}

