using AstraFlow.Mediator;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace SportsCore.Application.Queries;

/// <summary>
/// Handles <see cref="GetSportsQuery"/> by returning canonical active sports.
/// </summary>
public sealed class GetSportsQueryHandler
    : IRequestHandler<GetSportsQuery, Result<IReadOnlyList<SportDto>>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetSportsQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<IReadOnlyList<SportDto>>> Handle(
        GetSportsQuery request,
        CancellationToken ct
    )
    {
        return await _sportsContract.GetActiveSportsAsync(ct);
    }
}

/// <summary>
/// Handles <see cref="GetDisciplinesBySportQuery"/> by returning active disciplines for a sport.
/// </summary>
public sealed class GetDisciplinesBySportQueryHandler
    : IRequestHandler<GetDisciplinesBySportQuery, Result<IReadOnlyList<DisciplineDto>>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetDisciplinesBySportQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<IReadOnlyList<DisciplineDto>>> Handle(
        GetDisciplinesBySportQuery request,
        CancellationToken ct
    )
    {
        return await _sportsContract.GetDisciplinesBySportAsync(request.SportId, ct);
    }
}

/// <summary>
/// Handles <see cref="GetSportByIdQuery"/> by resolving a single active canonical sport.
/// </summary>
public sealed class GetSportByIdQueryHandler : IRequestHandler<GetSportByIdQuery, Result<SportDto>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetSportByIdQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<SportDto>> Handle(GetSportByIdQuery request, CancellationToken ct)
    {
        var result = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (result.IsFailure)
        {
            return Result.Failure<SportDto>(result.Error);
        }

        if (result.Value is null)
        {
            return Result.Failure<SportDto>(
                Error.NotFound("SportsCore.Sport.NotFound", "Sport not found.")
            );
        }

        return Result<SportDto>.Success(result.Value);
    }
}
