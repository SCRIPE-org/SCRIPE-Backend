using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record GetSeasonsQuery() : IQuery<Result<IReadOnlyList<SeasonDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetSeasonsQueryHandler
    : IRequestHandler<GetSeasonsQuery, Result<IReadOnlyList<SeasonDto>>>
{
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly ICurrentUser _currentUser;

    public GetSeasonsQueryHandler(
        IAcademyRepository<AcademySeason> seasonRepository,
        ICurrentUser currentUser
    )
    {
        _seasonRepository = seasonRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<SeasonDto>>> Handle(
        GetSeasonsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<SeasonDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var seasons = await _seasonRepository.FindAsync(
            s => s.TenantId == tenantId && !s.IsDeleted,
            ct
        );

        IReadOnlyList<SeasonDto> dtos = seasons
            .OrderByDescending(s => s.StartDate)
            .Select(s => new SeasonDto(
                s.Id,
                s.NameEn,
                s.NameAr,
                s.StartDate,
                s.EndDate,
                s.Status.ToString(),
                s.RowVersion is { Length: > 0 } ? Convert.ToBase64String(s.RowVersion) : null
            ))
            .ToList();

        return Result<IReadOnlyList<SeasonDto>>.Success(dtos);
    }
}
