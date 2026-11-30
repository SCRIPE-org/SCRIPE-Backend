using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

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
) : ICommand<ProgramDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-programs";
}

public sealed class CreateProgramCommandHandler
    : IRequestHandler<CreateProgramCommand, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;

    public CreateProgramCommandHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker featureChecker
    )
    {
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    public async Task<Result<ProgramDto>> Handle(CreateProgramCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ProgramDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<ProgramDto>(
                Error.Validation("NameEn", "English program name is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<ProgramDto>(
                Error.Validation("NameAr", "Arabic program name is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return Result.Failure<ProgramDto>(
                Error.Validation("Code", "Program code is required.")
            );
        }

        if (request.MinAge < 0 || request.MaxAge < request.MinAge)
        {
            return Result.Failure<ProgramDto>(
                Error.Validation("AgeRange", "Valid age range is required (MinAge <= MaxAge).")
            );
        }

        var quotaError = await ProgramQuotaGuard.EnsureWithinProgramQuotaAsync(
            tenantId,
            _programRepository,
            _featureChecker,
            ct
        );
        if (quotaError is not null)
        {
            return Result.Failure<ProgramDto>(quotaError);
        }

        // Validate Sport exists in SportsCore
        var sportResult = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (!sportResult.IsSuccess)
        {
            return Result.Failure<ProgramDto>(sportResult.Error);
        }

        if (sportResult.Value == null)
        {
            return Result.Failure<ProgramDto>(
                Error.NotFound("Sport does not exist in Sports Core catalog.")
            );
        }

        // Validate Discipline belongs to Sport if provided
        if (request.DisciplineId.HasValue)
        {
            var disciplinesResult = await _sportsContract.GetDisciplinesBySportAsync(
                request.SportId,
                ct
            );
            if (!disciplinesResult.IsSuccess)
            {
                return Result.Failure<ProgramDto>(disciplinesResult.Error);
            }

            if (!disciplinesResult.Value.Any(d => d.Id == request.DisciplineId.Value))
            {
                return Result.Failure<ProgramDto>(
                    Error.Validation(
                        "DisciplineId",
                        "Discipline does not belong to the selected Sport."
                    )
                );
            }
        }

        var program = new AcademyProgram
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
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
            Version = 1,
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

public sealed record PublishProgramCommand(Guid ProgramId)
    : ICommand<ProgramDto>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class PublishProgramCommandHandler
    : IRequestHandler<PublishProgramCommand, Result<ProgramDto>>
{
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public PublishProgramCommandHandler(
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<ProgramDto>> Handle(
        PublishProgramCommand request,
        CancellationToken ct
    )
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

        if (program.Status == ProgramStatus.Archived)
        {
            var quotaError = await ProgramQuotaGuard.EnsureWithinProgramQuotaAsync(
                tenantId,
                _programRepository,
                _featureChecker,
                ct
            );
            if (quotaError is not null)
            {
                return Result.Failure<ProgramDto>(quotaError);
            }
        }

        if (program.MinAge < 0 || program.MaxAge < program.MinAge)
        {
            return Result.Failure<ProgramDto>(
                Error.Validation("AgeRange", "Cannot publish program with invalid age bounds.")
            );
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

internal static class ProgramQuotaGuard
{
    public static async Task<Error?> EnsureWithinProgramQuotaAsync(
        Guid tenantId,
        IAcademyRepository<AcademyProgram> programRepository,
        IFeatureChecker featureChecker,
        CancellationToken ct
    )
    {
        var maxPrograms = await featureChecker.GetLimitAsync(tenantId, "Academy.MaxPrograms", ct);
        if (maxPrograms < 0)
        {
            return null;
        }

        var currentCount = await programRepository.CountAsync(
            p => p.TenantId == tenantId && !p.IsDeleted && p.Status != ProgramStatus.Archived,
            ct
        );

        return currentCount >= maxPrograms
            ? Error.Validation(
                "Quota.MaxPrograms",
                $"Tenant program quota ({maxPrograms}) has been reached."
            )
            : null;
    }
}
