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

    public GetProgramsQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser)
    {
        _programRepository = programRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ProgramDto>>> Handle(GetProgramsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<ProgramDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var programs = await _programRepository.GetAllAsync(ct);
        var query = programs.AsEnumerable();

        if (request.SportId.HasValue)
        {
            query = query.Where(p => p.SportId == request.SportId.Value);
        }

        if (request.IsPublishedOnly == true)
        {
            query = query.Where(p => p.Status == ProgramStatus.Published);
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
                p.Version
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

    public GetProgramByIdQueryHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        ICurrentUser currentUser)
    {
        _programRepository = programRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<ProgramDto>> Handle(GetProgramByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ProgramDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var program = await _programRepository.GetByIdAsync(request.ProgramId, ct);
        if (program == null)
        {
            return Result.Failure<ProgramDto>(Error.NotFound("Program not found."));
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
            program.Version
        );

        return Result<ProgramDto>.Success(dto);
    }
}
