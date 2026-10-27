using AstraFlow.Mediator;
using Core.Application.Common;
using SportsCore.Application.Contracts;
using SportsCore.Application.DTOs;

namespace SportsCore.Application.Queries;

public sealed class GetSportsQueryHandler
    : IRequestHandler<GetSportsQuery, Result<IReadOnlyList<SportDto>>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetSportsQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<IReadOnlyList<SportDto>>> Handle(GetSportsQuery request, CancellationToken ct)
    {
        var sports = await _sportsContract.GetActiveSportsAsync(ct);
        return Result<IReadOnlyList<SportDto>>.Success(sports);
    }
}

public sealed class GetDisciplinesBySportQueryHandler
    : IRequestHandler<GetDisciplinesBySportQuery, Result<IReadOnlyList<DisciplineDto>>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetDisciplinesBySportQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<IReadOnlyList<DisciplineDto>>> Handle(GetDisciplinesBySportQuery request, CancellationToken ct)
    {
        var disciplines = await _sportsContract.GetDisciplinesBySportAsync(request.SportId, ct);
        return Result<IReadOnlyList<DisciplineDto>>.Success(disciplines);
    }
}

public sealed class GetSportByIdQueryHandler
    : IRequestHandler<GetSportByIdQuery, Result<SportDto>>
{
    private readonly ISportsCoreContract _sportsContract;

    public GetSportByIdQueryHandler(ISportsCoreContract sportsContract)
    {
        _sportsContract = sportsContract;
    }

    public async Task<Result<SportDto>> Handle(GetSportByIdQuery request, CancellationToken ct)
    {
        var sport = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (sport == null)
        {
            return Result.Failure<SportDto>(Error.NotFound("Sport not found"));
        }

        return Result<SportDto>.Success(sport);
    }
}
