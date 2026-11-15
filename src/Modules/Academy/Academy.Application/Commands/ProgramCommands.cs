using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Commands;

public sealed record CreateProgramCommand(
    Guid SportId,
    Guid? DisciplineId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    int MinAge,
    int MaxAge,
    ProgramLevel Level,
    GenderCriteria GenderCriteria
) : IRequest<Result<ProgramDto>>;

public sealed class CreateProgramCommandHandler : IRequestHandler<CreateProgramCommand, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateProgramCommandHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<ProgramDto>> Handle(CreateProgramCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ProgramDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<ProgramDto>(Error.Validation("NameEn", "English program name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<ProgramDto>(Error.Validation("NameAr", "Arabic program name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return Result.Failure<ProgramDto>(Error.Validation("Code", "Program code is required."));
        }

        if (request.MinAge < 0 || request.MaxAge < request.MinAge)
        {
            return Result.Failure<ProgramDto>(Error.Validation("AgeRange", "Valid age range is required (MinAge <= MaxAge)."));
        }

        // Validate Sport exists in SportsCore
        var sport = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (sport == null)
        {
            return Result.Failure<ProgramDto>(Error.NotFound("Sport does not exist in Sports Core catalog."));
        }

        // Validate Discipline belongs to Sport if provided
        if (request.DisciplineId.HasValue)
        {
            var disciplines = await _sportsContract.GetDisciplinesBySportAsync(request.SportId, ct);
            if (!disciplines.Any(d => d.Id == request.DisciplineId.Value))
            {
                return Result.Failure<ProgramDto>(Error.Validation("DisciplineId", "Discipline does not belong to the selected Sport."));
            }
        }

        var program = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            SportId = request.SportId,
            DisciplineId = request.DisciplineId,
            Code = request.Code.Trim().ToUpperInvariant(),
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            DescriptionEn = request.DescriptionEn?.Trim(),
            DescriptionAr = request.DescriptionAr?.Trim(),
            MinAge = request.MinAge,
            MaxAge = request.MaxAge,
            Level = request.Level,
            GenderCriteria = request.GenderCriteria,
            Status = ProgramStatus.Draft,
            Version = 1
        };

        await _programRepository.AddAsync(program, ct);
        await _unitOfWork.SaveChangesAsync(ct);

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

public sealed record PublishProgramCommand(Guid ProgramId) : IRequest<Result<ProgramDto>>;

public sealed class PublishProgramCommandHandler : IRequestHandler<PublishProgramCommand, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public PublishProgramCommandHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<ProgramDto>> Handle(PublishProgramCommand request, CancellationToken ct)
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

        if (program.MinAge < 0 || program.MaxAge < program.MinAge)
        {
            return Result.Failure<ProgramDto>(Error.Validation("AgeRange", "Cannot publish program with invalid age bounds."));
        }

        program.Status = ProgramStatus.Published;
        program.Version += 1;

        _programRepository.Update(program);
        await _unitOfWork.SaveChangesAsync(ct);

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
