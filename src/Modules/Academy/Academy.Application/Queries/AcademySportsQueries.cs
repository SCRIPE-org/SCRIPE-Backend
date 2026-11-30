using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record GetAcademySetupSportsQuery
    : IQuery<Result<IReadOnlyList<AcademySetupSportDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAcademySetupSportsQueryHandler
    : IRequestHandler<GetAcademySetupSportsQuery, Result<IReadOnlyList<AcademySetupSportDto>>>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public GetAcademySetupSportsQueryHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser
    )
    {
        _tenantSportRepository = tenantSportRepository;
        _programRepository = programRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<AcademySetupSportDto>>> Handle(
        GetAcademySetupSportsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<AcademySetupSportDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        var sportsResult = await _sportsContract.GetActiveSportsAsync(ct);
        if (!sportsResult.IsSuccess)
        {
            return Result.Failure<IReadOnlyList<AcademySetupSportDto>>(sportsResult.Error);
        }

        var canonicalSports = sportsResult.Value;
        var tenantSports = await _tenantSportRepository.FindAsync(
            ts => ts.TenantId == tenantId,
            ct
        );
        var activePrograms = await _programRepository.FindAsync(
            p => p.TenantId == tenantId && !p.IsDeleted,
            ct
        );

        var programCountBySport = activePrograms
            .GroupBy(p => p.SportId)
            .ToDictionary(g => g.Key, g => g.Count());

        var enabledSportIds = tenantSports
            .Where(ts => ts.IsActive)
            .Select(ts => ts.SportId)
            .ToHashSet();

        var result = canonicalSports
            .Select(s => new AcademySetupSportDto(
                s.Id,
                s.Code,
                s.NameEn,
                s.NameAr,
                s.DescriptionEn,
                s.DescriptionAr,
                enabledSportIds.Contains(s.Id),
                programCountBySport.GetValueOrDefault(s.Id, 0)
            ))
            .ToList();

        IReadOnlyList<AcademySetupSportDto> dtos = result;
        return Result<IReadOnlyList<AcademySetupSportDto>>.Success(dtos);
    }
}

public sealed record GetAcademyTenantSportsQuery
    : IQuery<Result<IReadOnlyList<SportDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetAcademyTenantSportsQueryHandler
    : IRequestHandler<GetAcademyTenantSportsQuery, Result<IReadOnlyList<SportDto>>>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public GetAcademyTenantSportsQueryHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser
    )
    {
        _tenantSportRepository = tenantSportRepository;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<SportDto>>> Handle(
        GetAcademyTenantSportsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<SportDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var sportsResult = await _sportsContract.GetActiveSportsAsync(ct);
        if (!sportsResult.IsSuccess)
        {
            return Result.Failure<IReadOnlyList<SportDto>>(sportsResult.Error);
        }

        var canonicalSports = sportsResult.Value;
        var tenantSports = await _tenantSportRepository.FindAsync(
            ts => ts.TenantId == tenantId && ts.IsActive,
            ct
        );

        var enabledSportIds = tenantSports.Select(ts => ts.SportId).ToHashSet();

        // If tenant has no explicitly configured tenant sports, return all canonical sports
        IReadOnlyList<SportDto> filtered =
            enabledSportIds.Count == 0
                ? canonicalSports
                : canonicalSports.Where(s => enabledSportIds.Contains(s.Id)).ToList();

        return Result<IReadOnlyList<SportDto>>.Success(filtered);
    }
}
