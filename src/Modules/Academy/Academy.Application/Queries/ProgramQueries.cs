using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record GetProgramsQuery(Guid? SportId = null, bool? IsPublishedOnly = null)
    : IQuery<Result<IReadOnlyList<ProgramDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetProgramsQueryHandler
    : IRequestHandler<GetProgramsQuery, Result<IReadOnlyList<ProgramDto>>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;

    public GetProgramsQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroup> groupRepository
    )
    {
        _programRepository = programRepository;
        _currentUser = currentUser;
        _offeringRepository = offeringRepository;
        _groupRepository = groupRepository;
    }

    public async Task<Result<IReadOnlyList<ProgramDto>>> Handle(
        GetProgramsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<ProgramDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var programs = await _programRepository.FindAsync(
            p => p.TenantId == tenantId && !p.IsDeleted,
            ct
        );
        IEnumerable<AcademyProgram> query = programs;

        if (request.SportId.HasValue)
        {
            query = query.Where(p => p.SportId == request.SportId.Value);
        }

        if (request.IsPublishedOnly == true)
        {
            query = query.Where(p => p.Status == ProgramStatus.Published);
        }

        // Authoritative reconciliation of distinct group counts per program (DEF-004)
        // Deduplicates groups by distinct GroupId across multi-term / seasonal offerings.
        var offerings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted,
            ct
        );
        var offeringToProgram = offerings.ToDictionary(o => o.Id, o => o.ProgramId);
        var offeringIds = offeringToProgram.Keys.ToHashSet();

        var groups =
            offeringIds.Count == 0
                ? Array.Empty<TrainingGroup>()
                : await _groupRepository.FindAsync(
                    g =>
                        g.TenantId == tenantId
                        && !g.IsDeleted
                        && offeringIds.Contains(g.OfferingId),
                    ct
                );

        var groupCountsByProgram = groups
            .Where(g => offeringToProgram.ContainsKey(g.OfferingId))
            .GroupBy(g => offeringToProgram[g.OfferingId])
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).Distinct().Count());

        IReadOnlyList<ProgramDto> dtos = query
            .OrderBy(p => p.NameEn)
            .Select(p => new ProgramDto(
                p.Id,
                p.SportId,
                p.DisciplineId,
                p.Code,
                p.NameEn,
                p.NameAr,
                p.DescriptionEn,
                p.DescriptionAr,
                p.MinAge,
                p.MaxAge,
                p.Level.ToString(),
                p.GenderCriteria.ToString(),
                p.Status.ToString(),
                p.Version,
                groupCountsByProgram.GetValueOrDefault(p.Id, 0)
            ))
            .ToList();

        return Result<IReadOnlyList<ProgramDto>>.Success(dtos);
    }
}

public sealed record GetProgramByIdQuery(Guid ProgramId)
    : IQuery<Result<ProgramDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetProgramByIdQueryHandler
    : IRequestHandler<GetProgramByIdQuery, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;

    public GetProgramByIdQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<TrainingGroup> groupRepository
    )
    {
        _programRepository = programRepository;
        _currentUser = currentUser;
        _offeringRepository = offeringRepository;
        _groupRepository = groupRepository;
    }

    public async Task<Result<ProgramDto>> Handle(GetProgramByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ProgramDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;
        var program = await _programRepository.GetByIdAsync(request.ProgramId, ct);
        if (program == null || program.TenantId != tenantId || program.IsDeleted)
        {
            return Result.Failure<ProgramDto>(Error.NotFound("Program not found."));
        }

        var offerings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted && o.ProgramId == program.Id,
            ct
        );
        var offeringIds = offerings.Select(o => o.Id).ToHashSet();
        var groups =
            offeringIds.Count == 0
                ? Array.Empty<TrainingGroup>()
                : await _groupRepository.FindAsync(
                    g =>
                        g.TenantId == tenantId
                        && !g.IsDeleted
                        && offeringIds.Contains(g.OfferingId),
                    ct
                );
        var groupCount = groups.Select(g => g.Id).Distinct().Count();

        var dto = new ProgramDto(
            program.Id,
            program.SportId,
            program.DisciplineId,
            program.Code,
            program.NameEn,
            program.NameAr,
            program.DescriptionEn,
            program.DescriptionAr,
            program.MinAge,
            program.MaxAge,
            program.Level.ToString(),
            program.GenderCriteria.ToString(),
            program.Status.ToString(),
            program.Version,
            groupCount
        );

        return Result<ProgramDto>.Success(dto);
    }
}
