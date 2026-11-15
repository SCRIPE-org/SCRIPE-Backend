using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Queries;

public sealed record GetProgramsQuery(
    Guid? SportId = null,
    bool? IsPublishedOnly = null
) : IRequest<Result<IReadOnlyList<ProgramDto>>>;

public sealed class GetProgramsQueryHandler : IRequestHandler<GetProgramsQuery, Result<IReadOnlyList<ProgramDto>>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<ProgramOffering>? _offeringRepository;
    private readonly IAcademyRepository<TrainingGroup>? _groupRepository;

    public GetProgramsQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser,
        IAcademyRepository<ProgramOffering>? offeringRepository = null,
        IAcademyRepository<TrainingGroup>? groupRepository = null)
    {
        _programRepository = programRepository;
        _currentUser = currentUser;
        _offeringRepository = offeringRepository;
        _groupRepository = groupRepository;
    }

    public async Task<Result<IReadOnlyList<ProgramDto>>> Handle(GetProgramsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<ProgramDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var programs = await _programRepository.GetAllAsync(ct);
        var query = programs.Where(p => p.TenantId == tenantId);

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
        Dictionary<Guid, int> groupCountsByProgram = new();
        if (_offeringRepository != null && _groupRepository != null)
        {
            var offerings = await _offeringRepository.FindAsync(o => o.TenantId == tenantId, ct);
            var offeringToProgram = offerings.ToDictionary(o => o.Id, o => o.ProgramId);
            var offeringIds = offeringToProgram.Keys.ToHashSet();

            var groups = await _groupRepository.FindAsync(g => g.TenantId == tenantId && offeringIds.Contains(g.OfferingId), ct);

            groupCountsByProgram = groups
                .Where(g => offeringToProgram.ContainsKey(g.OfferingId))
                .GroupBy(g => offeringToProgram[g.OfferingId])
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => x.Id).Distinct().Count()
                );
        }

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

public sealed record GetProgramByIdQuery(Guid ProgramId) : IRequest<Result<ProgramDto>>;

public sealed class GetProgramByIdQueryHandler : IRequestHandler<GetProgramByIdQuery, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IAcademyRepository<ProgramOffering>? _offeringRepository;
    private readonly IAcademyRepository<TrainingGroup>? _groupRepository;

    public GetProgramByIdQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser,
        IAcademyRepository<ProgramOffering>? offeringRepository = null,
        IAcademyRepository<TrainingGroup>? groupRepository = null)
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
            return Result.Failure<ProgramDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var program = await _programRepository.GetByIdAsync(request.ProgramId, ct);
        if (program == null || program.TenantId != tenantId)
        {
            return Result.Failure<ProgramDto>(Error.NotFound("Program not found."));
        }

        int groupCount = 0;
        if (_offeringRepository != null && _groupRepository != null)
        {
            var offerings = await _offeringRepository.FindAsync(o => o.TenantId == tenantId && o.ProgramId == program.Id, ct);
            var offeringIds = offerings.Select(o => o.Id).ToHashSet();
            var groups = await _groupRepository.FindAsync(g => g.TenantId == tenantId && offeringIds.Contains(g.OfferingId), ct);
            groupCount = groups.Select(g => g.Id).Distinct().Count();
        }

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
